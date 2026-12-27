"""Cevrilmis eklentileri yedekteki asliyla alan alan karsilastirir: metin olmayan bir alan degismisse bozulmadir. Yalniz okur.
kullanim: python bozulma.py <ModBackups klasoru> <oyun klasoru parcasi>"""
import sys,os,json,struct,zlib,collections
def alanlar(d):
    H=20 if d[20:24]==b'HEDR' else 24; o=0
    while o+H<=len(d):
        t=d[o:o+4]; s=struct.unpack_from('<I',d,o+4)[0]
        if t==b'GRUP': o+=H; continue
        f,fid=struct.unpack_from('<II',d,o+8); x=d[o+H:o+H+s]; hd=d[o+8:o+H]; o+=H+s
        if f&0x40000:
            try: x=zlib.decompress(x[4:])
            except zlib.error: yield t,fid,hd,None; continue
        L=[]; q=0; big=0
        while q+6<=len(x):
            k=x[q:q+4]; z=struct.unpack_from('<H',x,q+4)[0]; q+=6
            if k==b'XXXX': big=struct.unpack_from('<I',x,q)[0]; q+=z; continue
            if big: z,big=big,0
            L.append((k,x[q:q+z])); q+=z
        yield t,fid,hd,L
# Yaziya benzese de ekranda gorunmeyen alanlar: ic ad, model ve doku yolu, ana dosya adi. Degismeleri her zaman bozulmadir.
TEKNIK={b'EDID',b'MAST',b'MODL',b'MOD2',b'MOD3',b'MOD4',b'MOD5',b'ICON',b'MICO',b'ICO2',b'MIC2',b'TX00',b'TX01',b'TX02',b'TX03',b'TX04',b'TX05',b'TX06',b'TX07'}
def metin(b):
    if not b or b[-1]!=0: return False
    b=b[:-1]
    if any(c<32 and c not in(9,10,13) for c in b): return False
    try: b.decode('utf-8')
    except UnicodeDecodeError: return sum(c>127 for c in b)<=max(1,len(b)//4) and len(b)>4
    return True
if __name__=='__main__':
    R,oy=sys.argv[1:3]; asil={}
    for r,_,fs in os.walk(R):
        if 'manifest.json' not in fs: continue
        try: M=json.load(open(os.path.join(r,'manifest.json'),encoding='utf-8-sig'))
        except Exception as e: print('manifest okunamadi',r,e); continue
        for m in (M if isinstance(M,list) else M.get('Entries') or M.get('Files') or []):
            if not isinstance(m,dict): continue
            t=m.get('Target','')
            if m.get('Backup') and oy.lower() in t.lower() and t.lower().endswith(('.esp','.esm','.esl')): asil.setdefault(t.lower(),[]).append((r,m))
    bak=boz=0; say=collections.Counter(); yazi=collections.Counter()
    for t,L in sorted(asil.items()):
        if not os.path.exists(t): continue
        n=open(t,'rb').read(); en=None
        for r,m in sorted(L,key=lambda v:v[0]):
            p=os.path.join(r,m['Backup'])
            if not os.path.exists(p): continue
            b=open(p,'rb').read(); A=list(alanlar(b)); B=list(alanlar(n))
            if [(x[0],x[1]) for x in A]==[(x[0],x[1]) for x in B]: en=(p,A,B); break
        if not en: print('ESLESEN YEDEK YOK',os.path.basename(t)); continue
        bak+=1; K=[]
        for a,c in zip(en[1],en[2]):
            if a[2]!=c[2] : K.append((a[0],b'BASLIK',a[1],a[2],c[2]))
            if a[3] is None or c[3] is None: continue
            if [x[0] for x in a[3]]!=[x[0] for x in c[3]]: K.append((a[0],b'SIRA',a[1],b'',b'')); continue
            for x,y in zip(a[3],c[3]):
                if x[1]!=y[1] and x[0]!=b'VMAD':
                    if x[0] in TEKNIK or not metin(x[1]): K.append((a[0],x[0],a[1],x[1],y[1]))
                    else: yazi[a[0].decode()+':'+x[0].decode()]+=1
        if K:
            boz+=1; print('BOZUK',os.path.basename(t),len(K),'yedek',en[0])
            for k in K[:4]: print('    ',k[0].decode(),k[1].decode(),f'{k[2]:08X}',k[3][:24],'->',k[4][:24])
            for k in K: say[k[0].decode()+':'+k[1].decode()]+=1
    print('karsilastirilan',bak,'bozuk',boz,dict(say))
    print('degisen yazi alanlari (VMAD ayrica denetlenmez)',dict(yazi.most_common()))
