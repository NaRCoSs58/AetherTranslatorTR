"""Program yazılarını XAML ve C# kaynaklarından toplar, dictionaries/arayuz.tsv dosyasını günceller.
İlk satır dil kodlarıdır (tr en ru ...). Yeni dil: başlığa kodu ekle (ör. de), betiği çalıştır. Dolu hücreye dokunulmaz."""
import re, os, sys, glob, json, html, time, urllib.request, urllib.parse, urllib.error
ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), '..', '..'))
APP = os.path.join(ROOT, 'src', 'BethesdaTrTranslator.App'); CORE = os.path.join(ROOT, 'src', 'BethesdaTrTranslator.Core')
TSV = os.path.join(ROOT, 'dictionaries', 'arayuz.tsv')
TR = re.compile('[ğşıİĞŞçÇöÖüÜ]'); LET = re.compile(r'[^\W\d_]{2}')
ESC = {'n': '\n', 't': '\t', 'r': '', '"': '"', '\\': '\\', "'": "'", '0': ''}

def literals(src):
    """(metin, satır başı) üretir; $"..{x}.." -> ..{0}.."""
    i, n, out = 0, len(src), []
    def string(i):
        verb = interp = False
        while src[i] in '$@': verb |= src[i] == '@'; interp |= src[i] == '$'; i += 1
        i += 1; buf = []; hole = 0
        while i < n:
            c = src[i]
            if verb and c == '"':
                if src[i:i+2] == '""': buf.append('"'); i += 2; continue
                return ''.join(buf), i + 1
            if not verb and c == '"': return ''.join(buf), i + 1
            if not verb and c == '\\':
                if src[i+1] == 'u': buf.append(chr(int(src[i+2:i+6], 16))); i += 6; continue
                buf.append(ESC.get(src[i+1], '')); i += 2; continue
            if interp and c in '{}' and src[i:i+2] == c * 2: buf.append(c); i += 2; continue
            if interp and c == '{':
                d, i = 1, i + 1
                while d:
                    if src[i] in '"$@' and re.match(r'[$@]*"', src[i:i+3]): t, j = string(i); out.append((t, i)); i = j; continue
                    if src[i] == "'": i += 3 if src[i+1] != '\\' else 4; continue
                    d += (src[i] == '{') - (src[i] == '}'); i += 1
                buf.append('{%d}' % hole); hole += 1; continue
            buf.append(c); i += 1
        return ''.join(buf), i
    while i < n:
        if src.startswith('//', i): i = src.find('\n', i); i = n if i < 0 else i; continue
        if src.startswith('/*', i): i = src.find('*/', i) + 2; continue
        if src[i] == "'": i += 3 if src[i+1] != '\\' else (8 if src[i+2] == 'u' else 4); continue
        if src.startswith('"""', i): i = src.find('"""', i + 3) + 3; continue
        if re.match(r'[$@]*"', src[i:i+3]):
            t, j = string(i); out.append((t, i)); i = j; continue
        i += 1
    return out

def collect():
    keys = {}
    for p in glob.glob(APP + '/*.xaml'):
        s = re.sub(r'<!--.*?-->', '', open(p, encoding='utf-8-sig').read(), flags=re.S)
        for m in re.finditer(r'\b(?:Text|Content|ToolTip|Header|Tag|Title)="([^"{][^"]*)"', s): keys[html.unescape(m.group(1))] = 1
        for m in re.finditer(r'>([^<>{}]*[^\W\d_]{2}[^<>{}]*)</(?:TextBlock|Run|TextBlock\.ToolTip)>', s): keys[html.unescape(re.sub(r'\s+', ' ', m.group(1)).strip())] = 1
    for p in glob.glob(APP + '/*.cs') + [x for x in glob.glob(CORE + '/**/*.cs', recursive=True) if re.search(r'Performance|Automation|Deployment|Games', x)]:
        if re.search(r'[\\/](obj|bin)[\\/]', p): continue
        src = open(p, encoding='utf-8-sig').read(); ui = p.startswith(APP)
        for t, at in literals(src):
            a = src.rfind('\n', 0, at) + 1; b = src.find('\n', at); line = src[a:b]
            shown = re.search(r'Text|Content|Header|ToolTip|Title|Button|MessageBox|Log|Status|Report|=>|Invoke|Detail|Row|Label', line)
            if TR.search(t) and (ui or shown) or ui and shown and re.fullmatch(r'[A-Z][a-z]+( [\w{}.,:!?…-]+)*', t) and ' ' in t: keys[t] = 1
    def ok(t):
        t = t.strip()
        return LET.search(t) and not re.search(r'\(\?|\\b|\[[^\]]*-[^\]]*\]|\|.*\|', t) and not re.search(r'[\\^$]|pack:|https?:|\.(png|cs|dll|xaml|ttf|json)$|^[\w.]+/[\w./]+$|^#', t) and '\t' not in t and len(t) < 900 and not re.fullmatch(r'[a-z_]+', t) and not t.startswith('Btn')
    return sorted({t.strip() for t in keys if ok(t)})

def google(lines, lang, source='tr'):
    """Tek istekte çok satır; satır sayısı tutmazsa boş döner."""
    q = urllib.parse.urlencode({'client': 'gtx', 'sl': source, 'tl': lang, 'dt': 't', 'q': '\n'.join(l.replace('\n', ' ¶ ') for l in lines)}).encode()
    for k in range(5):
        try:
            with urllib.request.urlopen('https://translate.googleapis.com/translate_a/single', q, timeout=40) as f: out = ''.join(x[0] for x in json.load(f)[0] if x[0]).split('\n')
            return [re.sub(r' ?¶ ?', '\n', o).strip() for o in out] if len(out) == len(lines) else [''] * len(lines)
        except urllib.error.HTTPError as e:
            if e.code != 429: raise
            time.sleep(60 * (k + 1))
    raise SystemExit('çeviri sınırı doldu; sonra yeniden çalıştır (yapılanlar yazıldı)')
BRAND = re.compile(r'Arvelion|Azure|Bethesda|Bing|ChatGPT|Claude|Creation|DeepL|Dragonborn|Fallout|FPS|Google|LOOT|MO2|Mod Organizer|MyMemory|Nexus|Oblivion|Quick Configuration|Skyrim|Starfield|Steam|Vortex|Windows|ZIP|MP3', re.I)
def brands(s): return {m.lower() for m in BRAND.findall(s)}
def polish(k, v):
    """Makine çevirisinin bilinen kusurları: küçük baş harf, mod/mode, motor."""
    if re.search(r'\bmod', k, re.I) and not re.search(r'modu\b|moda\b', k, re.I):
        v = re.sub(r'\b([Mm])ode(s?)\b', r'\1od\2', v); v = re.sub(r'\bMODE(S?)\b', r'MOD\1', v)
    if 'motor' in k.lower(): v = re.sub(r'\b([Mm])otor(s?)\b', r'engine\2', v)
    a = re.search(r'[^\W\d_]', k); b = re.search(r'[^\W\d_]', v)
    if a and b and a.group().isupper() and v[:b.start()] == k[:a.start()]: v = v[:b.start()] + b.group().upper() + v[b.start()+1:]
    return v
def by_hand(table, head):
    rows = [l.rstrip('\n').split('\t') for l in open(os.path.join(os.path.dirname(os.path.abspath(__file__)), 'elle.tsv'), encoding='utf-8')]
    for r in rows[1:]:
        for lang, v in zip(rows[0][1:], r[1:]):
            if lang in head: table.setdefault(U(r[0]), [''] * (len(head) - 1))[head.index(lang) - 1] = U(v)

E = lambda s: s.replace('\\', '\\\\').replace('\n', '\\n'); U = lambda s: s.replace('\\n', '\n').replace('\\\\', '\\')
def holes(s): return sorted(re.findall(r'\{\d+\}', s))
if __name__ == '__main__':
    head, old = ['tr', 'en', 'ru'], {}
    if os.path.exists(TSV):
        rows = [l.rstrip('\n').split('\t') for l in open(TSV, encoding='utf-8')]; head = rows[0]
        old = {U(r[0]): [U(c) for c in r[1:]] for r in rows[1:]}
    keys = collect(); print('yazi', len(keys), 'yeni', len([k for k in keys if k not in old]))
    if '--say' in sys.argv: sys.exit()
    table = {k: (old.get(k, []) + [''] * len(head))[:len(head) - 1] for k in keys}
    def save():
        with open(TSV, 'w', encoding='utf-8', newline='\n') as f:
            f.write('\t'.join(head) + '\n')
            for k in sorted(table): f.write('\t'.join(E(x) for x in [k] + table[k]) + '\n')
    for name in sorted(glob.glob(sys.argv[1] + '/*.tsv')) if len(sys.argv) > 1 else []:  # hazır çeviri: tr en ru
        for l in open(name, encoding='utf-8'):
            c = l.rstrip('\n').split('\t')
            if len(c) == 3 and U(c[0]) in table and holes(c[0]) == holes(c[1]) == holes(c[2]): table[U(c[0])][:2] = [U(c[1]), U(c[2])]
    # elle.tsv: gözle düzeltilmiş kısa yazılar her zaman üstündür
    by_hand(table, head)
    for i, lang in enumerate(head[1:]):
        todo = [k for k in keys if not table[k][i]]; size = 40
        while todo:
            part, todo = todo[:size], todo[size:]
            for k, v in zip(part, google([table[k][0] or k for k in part] if lang != 'en' else part, lang, 'tr' if lang == 'en' else 'en')):
                v = polish(k, v)
                if v and holes(v) == holes(k) and brands(k) <= brands(v): table[k][i] = v
            save(); time.sleep(1.5)
            if not todo and size > 1: size = 1; todo = [k for k in keys if not table[k][i]][:60]
    save()
    for i, lang in enumerate(head[1:]): print(lang, sum(1 for c in table.values() if c[i]), '/', len(table))