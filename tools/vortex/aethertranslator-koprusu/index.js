// AetherTranslatorTR Köprüsü: program istek klasörüne küçük bir dosya bırakır, bu eklenti işi Vortex'in kendi
// işlevleriyle yapar ve yanıt yazar. İnternete bağlanmaz; yalnızca Vortex'te zaten kurulu olan modlara dokunur.
const fs = require("fs");
const path = require("path");
const { actions, util, log } = require("vortex-api");

const VERSION = "1.0.0";
const MAX_AGE_MS = 5 * 60 * 1000; // bekleyip bayatlamış istek sonradan kendiliğinden çalışmasın

const root = path.join(process.env.LOCALAPPDATA || "", "AetherTranslatorTR", "Vortex");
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

async function run(api, request) {
  if (request.islem === "yokla") return { dagitildi: false };
  const state = api.getState();
  const mods = state.persistent.mods?.[request.oyun] || {};
  const modId = Object.keys(mods).find(id => id === request.mod)
    || Object.keys(mods).find(id => mods[id]?.installationPath === request.mod);
  if (!modId) throw new Error("Bu mod Vortex'in listesinde yok.");
  const profileId = state.settings.profiles?.lastActiveProfile?.[request.oyun];
  const profile = state.persistent.profiles?.[profileId];
  if (!profile) throw new Error("Vortex'te bu oyunun profili yok.");
  if (Object.keys(state.session?.base?.toolsRunning || {}).length > 0) throw new Error("Oyun ya da bir mod aracı açık.");

  if (request.islem === "ac" || request.islem === "kapat") {
    await setEnabled(api, request.oyun, profileId, modId, request.islem === "ac");
  } else if (request.islem === "kaldir") {
    // İndirilmiş arşiv durur; mod Vortex'in "İndirilenler" listesinden yeniden kurulabilir.
    await emit(api, "remove-mod", request.oyun, modId, emit);
  } else {
    throw new Error("Bilinmeyen istek.");
  }

  // Dağıtım yalnızca Vortex'te o an açık olan oyuna yapılabilir.
  const active = api.getState().persistent.profiles?.[api.getState().settings.profiles?.activeProfileId]?.gameId;
  if (request.dagit === false || active !== request.oyun) return { dagitildi: false };
  try {
    await emit(api, "deploy-mods", emit);
    if (typeof actions.setDeploymentNecessary === "function") api.store.dispatch(actions.setDeploymentNecessary(request.oyun, false));
    return { dagitildi: true };
  } catch (err) {
    return { dagitildi: false, uyari: util?.getErrorMessage?.(err) || err?.message || String(err) };
  }
}

function start(api) {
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
          log("warn", "AetherTranslatorTR isteği yapılamadı", { hata: reply.hata });
        }
        writeJson(path.join(outbox, name), reply);
      }
    } catch (err) {
      log("warn", "AetherTranslatorTR köprüsü istekleri okuyamadı", { hata: err?.message });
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
    try { start(context.api); } catch (err) { log("error", "AetherTranslatorTR köprüsü başlayamadı", { hata: err?.message }); }
  });
  return true;
}

module.exports = { default: init, run };
