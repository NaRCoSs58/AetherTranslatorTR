"""Bagimsiz satir kaniti: oyunun butun eklentilerini ve metin tablolarini programin kodunu KULLANMADAN okur,
programin dokumuyle karsilastirir. Programin gormedigi her satiri kayit turuyle listeler. Yalniz okur.
kullanim: python kanit.py <Data klasoru> <program dokumu.tsv> <rapor.tsv>"""
import os,struct,sys,zlib,re,collections,concurrent.futures as cf
try: import lz4.frame
except ImportError: lz4=None
LANG=('_en.','_english.')
KOD='cp1254' if len(sys.argv)>1 and re.search('oblivion|vegas|fallout 3',sys.argv[1],re.I) else 'cp1252' # eski oyunlarin Turkcesi cp1254
def ba2(p):
    with open(p,'rb') as b:
        h=b.read(24)
        if h[:4]!=b'BTDX' or h[8:12]!=b'GNRL': return {}
        v,n=struct.unpack_from('<I',h,4)[0],struct.unpack_from('<I',h,12)[0]; nt=struct.unpack_from('<Q',h,16)[0]
        b.seek(24+(8 if v in(2,3) else 0)); R=[struct.unpack('<I4sIIQIII',b.read(36)) for _ in range(n)]; b.seek(nt); out={}; hits=[]
        for r in R:
            l=struct.unpack('<H',b.read(2))[0]; nm=b.read(l).decode('latin1').lower().replace('/','\\')
            if nm.startswith('strings\\') and any(x in nm for x in LANG): hits.append((nm,r))
        for nm,r in hits: b.seek(r[4]); d=b.read(r[5] or r[6]); out[nm[8:]]=zlib.decompress(d) if r[5] else d
        return out
def bsa(p):
    with open(p,'rb') as b:
        h=b.read(36)
        if h[:4]!=b'BSA\0': return {}
        v,off,fl,nd,nf,ld,lf,_=struct.unpack_from('<8I',h,4); D=[]
        for _ in range(nd):
            if v==105: _,c,_,o=struct.unpack('<QIIQ',b.read(24))
            else: _,c,o=struct.unpack('<QII',b.read(16))
            D.append(c)
        F=[]
        for c in D:
            l=b.read(1)[0]; dn=b.read(l)[:-1].decode('latin1').lower()
            for _ in range(c): _,s,o=struct.unpack('<QII',b.read(16)); F.append((dn,s,o))
        N=b.read(lf).split(b'\0'); out={}
        for (dn,s,o),nm in zip(F,N):
            nm=nm.decode('latin1').lower()
            if dn!='strings' or not any(x in nm for x in LANG): continue
            z=bool(fl&4)^bool(s&0x40000000); s&=0x3fffffff; b.seek(o)
            if fl&0x100 and v>=104: l=b.read(1)[0]; b.read(l); s-=1+l
            if z: b.read(4); d=b.read(s-4); d=lz4.frame.decompress(d) if v==105 else zlib.decompress(d)
            else: d=b.read(s)
            out[nm]=d
        return out
def arc(p):
    try: return ba2(p) if p.lower().endswith('.ba2') else bsa(p)
    except Exception as e: return {'!'+os.path.basename(p):repr(e).encode()}
def ids(d):
    n=struct.unpack_from('<I',d,0)[0]; return {struct.unpack_from('<I',d,8+i*8)[0]:struct.unpack_from('<I',d,12+i*8)[0] for i in range(n)}
def metin(d,q,ext):
    q+=8+struct.unpack_from('<I',d,0)[0]*8
    if ext!='strings': l=struct.unpack_from('<I',d,q)[0]; return d[q+4:q+4+l].rstrip(b'\0')
    return d[q:d.index(b'\0',q)]
def dec(b):
    try: return b.decode('utf-8')
    except UnicodeDecodeError: return b.decode(KOD,'replace')
def esc(s): return s.replace('\\','\\\\').replace('\r','\\r').replace('\n','\\n').replace('\t','\\t')
def eklenti(p):
    """-> (yerellestirilmis mi, [(kayit,alt,formid,edid,veri)], sayac)"""
    d=open(p,'rb').read()
    if d[:4]!=b'TES4': return None
    loc=bool(struct.unpack_from('<I',d,8)[0]&0x80); out=[]; bad=0; nrec=0; o=0; e=len(d); H=20 if struct.unpack_from('<I',d,4)[0]+20<e and d[20:24]==b'HEDR' else 24
    while o+H<=e:
        t=d[o:o+4]; s=struct.unpack_from('<I',d,o+4)[0]
        if t==b'GRUP': o+=H; continue
        nrec+=1; f,fid=struct.unpack_from('<II',d,o+8); x=d[o+H:o+H+s]; o+=H+s
        if f&0x40000:
            try: x=zlib.decompress(x[4:])
            except zlib.error: bad+=1; continue
        q=0; big=0; ed=''
        while q+6<=len(x):
            k=x[q:q+4]; z=struct.unpack_from('<H',x,q+4)[0]; q+=6
            if k==b'XXXX': big=struct.unpack_from('<I',x,q)[0]; q+=z; continue
            if big: z,big=big,0
            v=x[q:q+z]; q+=z
            if k==b'EDID': ed=dec(v.rstrip(b'\0')); continue
            if loc:
                if z==4 and v!=b'\0\0\0\0': out.append((t.decode('latin1'),k.decode('latin1'),fid,ed,struct.unpack('<I',v)[0]))
            elif z>=4 and v[-1]==0 and b'\0' not in v[:-1] and re.search(rb'[A-Za-z]{2}',v) and not re.search(rb'[\x01-\x08\x0b\x0c\x0e-\x1f]',v): out.append((t.decode('latin1'),k.decode('latin1'),fid,ed,dec(v[:-1])))
    return loc,out,nrec,bad
def bir(a):
    p,T=a
    try: r=eklenti(p)
    except Exception as ex: return os.path.basename(p),None,repr(ex)
    if r and r[0]:
        S=set().union(*[set(ids(d)) for d in T.values()]) if T else set()
        r=(True,[x for x in r[1] if x[4] in S],r[2],r[3])
    return os.path.basename(p),r,''
if __name__=='__main__':
    G,dump,rap=sys.argv[1:4]; fs=os.listdir(G)
    P=[f for f in fs if f.lower().endswith(('.esp','.esm','.esl'))]
    prog=collections.defaultdict(lambda:(set(),set())); n=0
    for l in open(dump,encoding='utf-8'):
        c=l.rstrip('\n').split('\t'); n+=1
        i,t=prog[c[0].lower()]
        if int(c[2],16): i.add(int(c[2],16))
        t.add(c[6])
    A=[os.path.join(G,f) for f in fs if f.lower().endswith(('.bsa','.ba2')) and not re.search('texture|voice|sound|mesh|animation',f.lower())]
    T={}
    with cf.ProcessPoolExecutor(6) as X:
        for r in X.map(arc,A): T.update(r)
        for k in [k for k in T if k[0]=='!']: print('ARSIV OKUNAMADI',k,T.pop(k))
        sd=os.path.join(G,'Strings')
        if os.path.isdir(sd):
            for f in os.listdir(sd):
                if any(x in f.lower() for x in LANG): T.setdefault(f.lower(),open(os.path.join(sd,f),'rb').read())
        by=collections.defaultdict(dict)
        for k,d in T.items():
            m=re.match(r'(.+)_(?:en|english)\.(\w+)$',k)
            if m: by[m[1]][m[2]]=d
        J=[(os.path.join(G,p),by.get(os.path.splitext(p)[0].lower(),{})) for p in P]
        R=list(X.map(bir,J))
    kayip=[]; tot=gor=0; satir=collections.Counter()
    for (pt,tb),(nm,r,err) in zip(J,R):
        if not r: print('EKLENTI OKUNAMADI',nm,err); continue
        pi,pt2=prog.get(nm.lower(),(set(),set())); taranmadi=nm.lower() not in prog
        if r[3]: print('ACILAMAYAN KAYIT',nm,r[3],'(elle bakilmali)')
        if r[0]:
            use={}
            for a in r[1]: use.setdefault(a[4],a)
            for ext,d in tb.items():
                for i,q in ids(d).items():
                    s=metin(d,q,ext)
                    if not s.strip(): continue
                    tot+=1
                    if i in pi: gor+=1; continue
                    a=use.get(i); kayip.append((nm,'TABLO',f'{a[0]}:{a[1]}' if a else 'kullanan kayit yok',f'{i:08X}',a[3] if a else '',esc(dec(s)),'eklenti taranmadi' if taranmadi else ''))
        else:
            for rt,sr,fid,ed,s in r[1]:
                if esc(s) in pt2: tot+=1; gor+=1; continue
                kayip.append((nm,'GOMULU',f'{rt}:{sr}',f'{fid:08X}',ed,esc(s),'eklenti taranmadi' if taranmadi else ''))
    with open(rap,'w',encoding='utf-8') as w:
        for k in kayip: w.write('\t'.join(k)+'\n')
    tk=[k for k in kayip if k[1]=='TABLO']; print('programin hic acmadigi eklentiler:',[p for p in P if p.lower() not in prog] or 'yok'); print(f'eklenti {len(P)} | program satiri {n} | tablo eksigi {len(tk)} | gomulu aday {len(kayip)-len(tk)} | iki tarafin da gordugu {gor}')
    for ad,L in(('TABLO',tk),('GOMULU',[k for k in kayip if k[1]=='GOMULU'])):
        c=collections.defaultdict(list)
        for k in L: c[k[2]].append(k)
        print('==',ad)
        for k,v in sorted(c.items(),key=lambda x:-len(x[1]))[:70]: print(f'{len(v):6} {k:10} '+' | '.join(x[5][:45] for x in v[::max(1,len(v)//3)][:3]))
