"""Baska bir eklentinin ezdigi oyun satirlarinin Turkcesini oyunun kurulu tablosundan bulur (kayit no + alan + Ingilizcesi)."""
import sys,os,struct,collections,difflib,re,json
sp,arac,G,E=sys.argv[1:5]; sys.path.insert(0,arac); import kanit as K
p=os.path.join(G,E); d=open(p,'rb').read(1<<16); ms=[]; q=24; end=24+struct.unpack_from('<I',d,4)[0]
while q<end:
    z=struct.unpack_from('<H',d,q+4)[0]
    if d[q:q+4]==b'MAST': ms.append(d[q+6:q+5+z].decode())
    q+=6+z
print(ms)
T=collections.defaultdict(list); GEN=collections.defaultdict(collections.Counter)
for i,m in enumerate(ms):
    b=m[:-4]; en={}
    if not os.path.exists(os.path.join(G,'Strings',b+'_en.STRINGS')): print('tablo yok',m); continue
    for a in os.listdir(G):
        if a.lower().startswith(b.lower()+' - ') and a.lower().endswith('.ba2') and not re.search('texture|voice|sound|mesh|anim',a.lower()):
            en.update({k:v for k,v in K.arc(os.path.join(G,a)).items() if k.startswith(b.lower()+'_en.')})
    pair={}
    for ext in ('strings','dlstrings','ilstrings'):
        if f'{b.lower()}_en.{ext}' not in en or not os.path.exists(os.path.join(G,'Strings',f'{b}_en.{ext}')): print('kurulu tablo yok',b,ext); continue
        e=en[f'{b.lower()}_en.{ext}']; t=open(os.path.join(G,'Strings',f'{b}_en.{ext}'),'rb').read(); ti=K.ids(t)
        for sid,o in K.ids(e).items():
            if sid in ti: pair.setdefault(sid,[]).append((K.dec(K.metin(e,o,ext)),K.dec(K.metin(t,ti[sid],ext))))
    for rt,sr,fid,ed,sid in K.eklenti(os.path.join(G,m))[1]:
        for x in pair.get(sid,()):
            if x[0].strip(): T[((fid&0xffffff)|(fid>>24 if 0 else i)<<24,rt+':'+sr)].append(x); GEN[(rt+':'+sr,x[0])][x[1]]+=1
out={}; c=collections.Counter(); kalan=[]
for l in open(sp+'\\prog_Fallout4.tsv',encoding='utf-8'):
    x=l.rstrip('\n').split('\t')
    if x[0].lower()!=E.lower() or x[3]=='PEX': continue
    s=re.sub(r'\\(.)',lambda m:{'n':'\n','r':'\r','t':'\t','\\':'\\'}[m[1]],x[6]); key=(int(x[1],16),x[3]+':'+x[4]); kk=f'{x[1]}|{x[3]}:{x[4]}|{s}'
    N=lambda v:v.replace('\r','').strip()
    cand=T.get(key,[]); best=None; hit=[t for e,t in cand if N(e)==N(s)]; tur='ayni kayit'
    if not hit:
        g=GEN.get((key[1],s))
        if g: hit=[g.most_common(1)[0][0]]; tur='ayni metin ayni alan'
    if not hit:
        best=max(((difflib.SequenceMatcher(None,N(e),N(s),False).ratio(),e,t) for e,t in cand if abs(len(e)-len(s))<40 or len(s)>400),default=None,key=lambda v:v[0]) if len(s)<6000 else None
        if best and best[0]>=.93 and re.findall(r'\d+|<[^>]+>|%',best[1])==re.findall(r'\d+|<[^>]+>|%',s): hit=[best[2]]; tur='yazim duzeltmesi'
    if hit and hit[0].strip(): out[kk]=hit[0]; c[tur]+=1
    else: c['kalan']+=1; kalan.append((x[1],key[1],x[6],K.esc(best[1]) if best and best[0]>.5 else '',K.esc(best[2]) if best and best[0]>.5 else ''))
print(dict(c)); json.dump(out,open(sp+'\\ezilen.json','w',encoding='utf-8'),ensure_ascii=False)
open(sp+'\\ezilen_kalan.tsv','w',encoding='utf-8').write('\n'.join('\t'.join(k) for k in kalan))
print(collections.Counter(k[1] for k in kalan).most_common(12))
