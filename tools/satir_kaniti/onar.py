"""Cevirinin bozdugu metin olmayan alanlari yedekteki asil degerine dondurur. --yaz verilmezse yalniz gosterir.
kullanim: python onar.py <ModBackups> <oyun parcasi> <yedek klasoru> [--yaz]"""
import sys,os,json,struct,zlib,hashlib,shutil
sys.path.insert(0,os.path.dirname(os.path.abspath(__file__))); import bozulma as B
def kur(d,F):
    """F: {(kayit turu,formid,alt,sira): asil bayt}. Dosyayi yeniden kurar; F bossa ayni baytlari verir."""
    n=[0]
    def kayit(o):
        t=d[o:o+4]; s,f,fid=struct.unpack_from('<III',d,o+4); x=d[o+24:o+24+s]
        if not any(k[0]==t and k[1]==fid for k in F): return d[o:o+24+s],24+s
        z=f&0x40000; y=zlib.decompress(x[4:]) if z else x; out=bytearray(); q=0; say={}; big=0
        while q+6<=len(y):
            k=y[q:q+4]; l=struct.unpack_from('<H',y,q+4)[0]
            if k==b'XXXX': big=struct.unpack_from('<I',y,q+6)[0]; out+=y[q:q+6+l]; q+=6+l; continue
            u=big or l; v=y[q+6:q+6+u]; i=say.get(k,0); say[k]=i+1
            if (t,fid,k,i) in F: v=F[(t,fid,k,i)]; assert not big; out+=k+struct.pack('<H',len(v))+v; n[0]+=1
            else: out+=y[q:q+6+u]
            big=0; q+=6+u
        assert q==len(y); y=bytes(out); x2=struct.pack('<I',len(y))+zlib.compress(y) if z else y
        return t+struct.pack('<I',len(x2))+d[o+8:o+24]+x2,24+s
    def blok(o,e):
        out=[]
        while o<e:
            if d[o:o+4]==b'GRUP':
                s=struct.unpack_from('<I',d,o+4)[0]; ic=blok(o+24,o+s); out.append(b'GRUP'+struct.pack('<I',len(ic)+24)+d[o+8:o+24]+ic); o+=s
            else: r,s=kayit(o); out.append(r); o+=s
        return b''.join(out)
    return blok(0,len(d)),n[0]
def asillar(R,oy):
    A={}
    for r,_,fs in os.walk(R):
        if 'manifest.json' not in fs: continue
        M=json.load(open(os.path.join(r,'manifest.json'),encoding='utf-8-sig'))
        for m in (M if isinstance(M,list) else []):
            if isinstance(m,dict) and m.get('Backup') and oy.lower() in m.get('Target','').lower() and m['Target'].lower().endswith(('.esp','.esm','.esl')): A.setdefault(m['Target'].lower(),[]).append((r,m))
    return A
if __name__=='__main__':
    R,oy,yed=sys.argv[1:4]; yaz='--yaz' in sys.argv
    for t,L in sorted(asillar(R,oy).items()):
        if not os.path.exists(t): continue
        n=open(t,'rb').read(); b=list(B.alanlar(n)); en=None
        for r,m in sorted(L,key=lambda v:v[0]):
            p=os.path.join(r,m['Backup'])
            if os.path.exists(p):
                a=list(B.alanlar(open(p,'rb').read()))
                if [x[:2] for x in a]==[x[:2] for x in b]: en=a; break
        if not en: continue
        F={}
        for a,c in zip(en,b):
            if not a[3] or not c[3] or [x[0] for x in a[3]]!=[x[0] for x in c[3]]: continue
            say={}
            for x,y in zip(a[3],c[3]):
                i=say.get(x[0],0); say[x[0]]=i+1
                if x[1]!=y[1] and (a[0]+x[0]) in (b'RACERNAM',b'LSCRTNAM'): F[(a[0],a[1],x[0],i)]=x[1]
        if not F: continue
        assert kur(n,{})[0]==n, 'yeniden kurma ayni degil '+t
        y,k=kur(n,F); assert k==len(F); son=list(B.alanlar(y))
        fark=sum(1 for p,q in zip(b,son) if p!=q); assert len(son)==len(b) and [x[:3] for x in son]==[x[:3] for x in b]
        print(os.path.basename(t),'onarilan alan',k,'degisen kayit',fark,'boyut',len(n),'->',len(y),'baglanti',os.stat(t).st_nlink)
        if yaz:
            os.makedirs(yed,exist_ok=True); q=os.path.join(yed,os.path.basename(t)); assert not os.path.exists(q); st=os.stat(t); shutil.copy2(t,q)
            assert hashlib.sha256(open(q,'rb').read()).digest()==hashlib.sha256(n).digest()
            with open(t,'r+b') as w: w.write(y); w.truncate()
            os.utime(t,ns=(st.st_atime_ns,st.st_mtime_ns)); assert open(t,'rb').read()==y; print('   yazildi')
