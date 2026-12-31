// Arvelion Köprüsü: program istek klasörüne küçük bir dosya bırakır, bu eklenti işi Vortex'in kendi
// işlevleriyle yapar ve yanıt yazar. İnternete bağlanmaz; yalnızca Vortex'te zaten kurulu olan modlara dokunur.
const fs = require("fs");
const path = require("path");
const { actions, util, log } = require("vortex-api");

const VERSION = "1.2.0";
const MAX_AGE_MS = 5 * 60 * 1000; // bekleyip bayatlamış istek sonradan kendiliğinden çalışmasın

const local = process.env.LOCALAPPDATA || "";
// Veri klasörü yeni ada taşınana kadar eski ad okunur.
const root = path.join(local, require("fs").existsSync(path.join(local, "ArvelionTranslator")) ? "ArvelionTranslator" : "AetherTranslatorTR", "Vortex");
const inbox = path.join(root, "istek");
const outbox = path.join(root, "yanit");

function writeJson(file, value) {
  fs.writeFileSync(file + ".tmp", JSON.stringify(value), "utf8");
  fs.renameSync(file + ".tmp", file);
}

const emit = (api, name, ...args) => new Promise((resolve, reject) =>
  api.events.emit(name, ...args.map(a => a === emit ? (err => (err ? reject(err) : resolve())) : a)));

async function setEnabled(api, gameId, profileId, modId, enabled) {
  if (typeof actions.setModsEnabled === "function") {
    await actions.setModsEnabled(api, profileId, [modId], enabled, { allowAutoDeploy: false });
  } else {
    api.store.dispatch(actions.setModEnabled(profileId, modId, enabled));
    api.events.emit("mods-enabled", [modId], enabled, gameId, { allowAutoDeploy: false });
  }
  const state = api.getState().persistent.profiles[profileId]?.modState?.[modId];
  if ((state?.enabled === true) !== enabled) throw new Error("Vortex değişikliği kabul etmedi.");
}

// Arşiv başka bir kurulu mod tarafından kullanılıyorsa silinmez.
async function deleteArchive(api, archiveId) {
  const state = api.getState();
  if (!archiveId || !state.persistent.downloads?.files?.[archiveId]) return;
  const used = Object.values(state.persistent.mods || {}).some(mods => Object.values(mods || {}).some(m => m?.archiveId === archiveId));
  if (!used) await emit(api, "remove-download", archiveId, emit, { confirmed: true });
}

const install = (api, archiveId) => new Promise((resolve, reject) =>
  api.events.emit("start-install-download", archiveId, { allowAutoEnable: false }, (err, id) => (err ? reject(err) : resolve(id))));

async function run(api, request) {
  if (request.islem === "yokla") return { dagitildi: false };
  const state = api.getState();
  const mods = state.persistent.mods?.[request.oyun] || {};
  let modId = Object.keys(mods).find(id => id === request.mod)
    || Object.keys(mods).find(id => mods[id]?.installationPath === request.mod);
  const archive = request.arsiv && state.persistent.downloads?.files?.[request.arsiv] ? request.arsiv : undefined;
  if (!modId && request.islem === "sil") { // zaten kaldırılmış: yalnız arşivi kalmış
    await deleteArchive(api, archive);
    return { dagitildi: true };
  }
  if (!modId && !(request.islem === "ac" && archive)) throw new Error(request.arsiv ? "İndirilen arşiv artık Vortex'te yok; modu yeniden indir." : "Bu mod Vortex'in listesinde yok.");
  const profileId = state.settings.profiles?.lastActiveProfile?.[request.oyun];
  const profile = state.persistent.profiles?.[profileId];
  if (!profile) throw new Error("Vortex'te bu oyunun profili yok.");
  if (Object.keys(state.session?.base?.toolsRunning || {}).length > 0) throw new Error("Oyun ya da bir mod aracı açık.");

  const result = { mod: modId, arsiv: "" };
  if (request.islem === "ac" || request.islem === "kapat") {
    if (!modId) { // kaldırılmış mod arşivinden yeniden kurulur
      const current = state.persistent.profiles?.[state.settings.profiles?.activeProfileId]?.gameId;
      if (current !== request.oyun) throw new Error("Önce Vortex'te bu oyunu aç.");
      result.mod = modId = await install(api, archive);
    }
    await setEnabled(api, request.oyun, profileId, modId, request.islem === "ac");
  } else if (request.islem === "kaldir" || request.islem === "sil") {
    // "kaldir": indirilmiş arşiv durur, mod yeniden kurulabilir. "sil": arşiv de silinir.
    const archiveId = mods[modId].archiveId;
    await emit(api, "remove-mod", request.oyun, modId, emit);
    if (request.islem === "sil") await deleteArchive(api, archiveId);
    else if (archiveId && state.persistent.downloads?.files?.[archiveId]) result.arsiv = archiveId;
  } else {
    throw new Error("Bilinmeyen istek.");
  }

  // Dağıtım yalnızca Vortex'te o an açık olan oyuna yapılabilir.
  const active = api.getState().persistent.profiles?.[api.getState().settings.profiles?.activeProfileId]?.gameId;
  if (request.dagit === false || active !== request.oyun) return { ...result, dagitildi: false };
  try {
    await emit(api, "deploy-mods", emit);
    if (typeof actions.setDeploymentNecessary === "function") api.store.dispatch(actions.setDeploymentNecessary(request.oyun, false));
    return { ...result, dagitildi: true };
  } catch (err) {
    return { ...result, dagitildi: false, uyari: util?.getErrorMessage?.(err) || err?.message || String(err) };
  }
}

// Skyrim ve Fallout 4 her açılışta plugins.txt dosyasını kendi başlığıyla yeniden yazar; Vortex bunu "dışarıdan
// değişti" sayıp her seferinde soru açıyordu. Açık eklentiler aynıysa soru gereksizdir.
function answerPluginQuestion(state, listText) {
  const lines = listText.split(/\r?\n/).map(l => l.trim());
  const fromGame = /used by (skyrim|fallout)/i.test(lines[0] || "");
  const names = lines.filter(l => l && !l.startsWith("#"));
  const native = id => state.loadOrder?.[id] === undefined;
  const now = new Set(names.filter(l => l.startsWith("*")).map(l => l.slice(1).toLowerCase()).filter(id => !native(id)));
  const wanted = new Set(Object.keys(state.loadOrder || {}).filter(id => state.loadOrder[id]?.enabled === true && names.some(n => n.replace(/^\*/, "").toLowerCase() === id)));
  const lost = [...wanted].filter(id => !now.has(id)), added = [...now].filter(id => !wanted.has(id));
  if (lost.length === 0 && added.length === 0) return fromGame ? "Revert" : "Keep"; // başka araç yalnız sırayı değiştirdiyse sıra korunur
  if (fromGame && lost.length > 0) return "Revert"; // oyunun kapattığı modlar açık kalsın
  return "Keep";
}

function quietPluginQuestion(api) {
  const ask = api.showDialog;
  if (typeof ask !== "function") return;
  api.showDialog = function (type, title, ...rest) {
    if (title === "Plugin list changed outside Vortex") {
      try {
        const profile = api.getState().persistent.profiles?.[api.getState().settings.profiles?.activeProfileId];
        const folder = { skyrimse: "Skyrim Special Edition", fallout4: "Fallout4" }[profile?.gameId];
        if (folder) {
          const action = answerPluginQuestion(api.getState(), fs.readFileSync(path.join(process.env.LOCALAPPDATA, folder, "plugins.txt"), "latin1"));
          log("info", "eklenti listesi sorusu kendiliğinden yanıtlandı", { yanit: action });
          return Promise.resolve({ action, input: {} });
        }
      } catch (err) {
        log("warn", "eklenti listesi okunamadı, soru gösteriliyor", { hata: err?.message });
      }
    }
    return ask.call(this, type, title, ...rest);
  };
}

function start(api) {
  quietPluginQuestion(api);
  fs.mkdirSync(inbox, { recursive: true });
  fs.mkdirSync(outbox, { recursive: true });
  let busy = false;

  const scan = async () => {
    if (busy) return;
    busy = true;
    try {
      for (const name of fs.readdirSync(inbox).filter(n => /^[0-9a-f]{32}\.json$/.test(n)).sort()) {
        const file = path.join(inbox, name);
        const reply = { id: name.slice(0, -5), tamam: false, dagitildi: false, hata: "", uyari: "" };
        try {
          const request = JSON.parse(fs.readFileSync(file, "utf8").replace(/^\uFEFF/, ""));
          fs.unlinkSync(file); // önce silinir: yarıda kalan istek ikinci kez çalışmaz
          if (!(Math.abs(Date.now() - request.zaman) < MAX_AGE_MS)) continue;
          Object.assign(reply, await run(api, request), { tamam: true });
        } catch (err) {
          reply.hata = err?.message || String(err);
          log("warn", "ArvelionTranslator isteği yapılamadı", { hata: reply.hata });
        }
        writeJson(path.join(outbox, name), reply);
      }
    } catch (err) {
      log("warn", "ArvelionTranslator köprüsü istekleri okuyamadı", { hata: err?.message });
    } finally {
      busy = false;
    }
  };

  const beat = () => { try { writeJson(path.join(root, "hazir.json"), { surum: VERSION, pid: process.pid, zaman: Date.now() }); } catch (err) { /* sonraki turda */ } };
  beat();
  try { fs.watch(inbox, () => { void scan(); }); } catch (err) { /* yoklama yeter */ }
  setInterval(() => { void scan(); }, 1000);
  setInterval(beat, 15000);
  void scan();
}

function init(context) {
  context.once(() => {
    try { start(context.api); } catch (err) { log("error", "ArvelionTranslator köprüsü başlayamadı", { hata: err?.message }); }
  });
  return true;
}

module.exports = { default: init, run, answerPluginQuestion };
