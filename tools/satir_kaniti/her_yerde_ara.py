"""Verilen sozleri oyunun butun dosyalarinda arar: acik dosyalar, onbellek klasorleri, exe, BA2 icleri (acilarak). UTF-8, UTF-16, zlib ve base64. Yalniz okur.
kullanim: python her_yerde_ara.py <sozler.txt> <klasor>..."""
import sys,os,re,zlib,struct,base64,concurrent.futures as cf,collections
ATLA=('.nif','.dds','.wav','.xwm','.fuz','.hkx','.btr','.bto','.tri','.wem','.bk2','.csg','.cdx','.psg','.lod','.uvd','.gid','.precomb','.jpg','.png')
def kalip(W): 
    L=[]
    for w in W:
        for ad,b in (('utf8',w.encode()),('utf16',w.encode('utf-16-le'))): L.append((w,ad,b.lower()))
        x=w.encode()
        for i in range(3): L.append((w,'base64',base64.b64encode(b'\0'*i+x)[(0,2,3)[i]:-4 if len(x)>9 else None]))
    return L
def bul(d,L):
    l=d.lower(); return {(w,a) for w,a,b in L if (b in d if a=='base64' else b in l)}
def dosya(a):
    p,L=a; out=[]; n=[0,0]
    try:
        s=os.path.getsize(p)
        if p.lower().endswith('.ba2'):
            with open(p,'rb') as b:
                h=b.read(24); n[0]=1
                if h[8:12]!=b'GNRL': return out,n
                v,c=struct.unpack_from('<I',h,4)[0],struct.unpack_from('<I',h,12)[0]; nt=struct.unpack_from('<Q',h,16)[0]
                b.seek(24+(8 if v in(2,3) else 0)); R=[struct.unpack('<I4sIIQIII',b.read(36)) for _ in range(c)]; b.seek(nt); N=[]
                for r in R: k=struct.unpack('<H',b.read(2))[0]; N.append(b.read(k).decode('latin1'))
                for nm,r in zip(N,R):
                    if nm.lower().endswith(ATLA): continue
                    b.seek(r[4]); d=b.read(r[5] or r[6]); n[1]+=1
                    if r[5]:
                        try: d=zlib.decompress(d)
                        except zlib.error: continue
                    if d[:3]==b'CWS':
                        try: d=zlib.decompress(d[8:])
                        except zlib.error: pass
                    for h2 in bul(d,L): out.append((p+' > '+nm,)+h2)
        else:
            if p.lower().endswith(ATLA) or s>3<<30: return out,n
            n[0]=1; d=open(p,'rb').read()
            for h in bul(d,L): out.append((p,)+h)
            if s<200<<20:
                for m in re.finditer(rb'\x78[\x01\x5e\x9c\xda]|\x1f\x8b\x08',d):
                    try: e=zlib.decompressobj(47).decompress(d[m.start():],1<<24)
                    except zlib.error: continue
                    if len(e)>40:
                        for h in bul(e,L): out.append((p+f' @{m.start():X} sikistirilmis',)+h)
    except OSError as e: out.append((p,'OKUNAMADI',str(e)))
    return out,n
if __name__=='__main__':
    W=[w.strip() for w in open(sys.argv[1],encoding='utf-8-sig') if w.strip()]; L=kalip(W); F=[]
    for k in sys.argv[2:]:
        for r,_,f in os.walk(k): F+=[os.path.join(r,x) for x in f]
    F.sort(key=lambda p:-os.path.getsize(p) if os.path.exists(p) else 0); t=[0,0]; S=collections.defaultdict(lambda:collections.defaultdict(set))
    with cf.ProcessPoolExecutor(6) as X:
        for o,n in X.map(dosya,[(p,L) for p in F]):
            t[0]+=n[0]; t[1]+=n[1]
            for p,w,a in o: S[w][p].add(a)
    print('bakilan dosya',t[0],'arsiv ici dosya',t[1])
    for w in W+['OKUNAMADI']:
        print('==',w,'->',len(S[w]),'yer'); 
        for p,a in list(S[w].items())[:7]: print('     ',p[-120:],sorted(a))
