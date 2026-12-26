import struct,os,zlib,mmap,collections,json,re
sp=os.environ['SPD']
def tab(p,dl):
    b=open(p,'rb').read(); n,sz=struct.unpack_from('<II',b); base=8+8*n; T={}
    for i in range(n):
        k,o=struct.unpack_from('<II',b,8+8*i); q=base+o
        if dl: l=struct.unpack_from('<I',b,q)[0]; s=b[q+4:q+4+l].rstrip(b'\0')
        else: s=b[q:b.index(b'\0',q)]
        T[k]=s.decode('utf8','replace')
    return T
E=tab(sp+'\\swf76\\en.strings',0); D=tab(sp+'\\swf76\\en.dlstrings',1); TE=tab(sp+'\\swf76\\tr.strings',0); TD=tab(sp+'\\swf76\\tr.dlstrings',1); print(len(E),len(D),len(TE),len(TD))
f=open(r'C:\Program Files (x86)\Steam\steamapps\common\Fallout76\Data\SeventySix.esm','rb'); m=mmap.mmap(f.fileno(),0,access=mmap.ACCESS_READ)
p=24+struct.unpack_from('<I',m,4)[0]; g=collections.OrderedDict()
while p<len(m):
    assert m[p:p+4]==b'GRUP'; s=struct.unpack_from('<I',m,p+4)[0]; g[m[p+8:p+12]]=(p,s); p+=s
print(len(g),[k.decode('latin1') for k in g][:200])
sub=collections.Counter(); S=set()
for G in (b'ENTM',):
    a,s=g[G]; q=a+24; n=0
    while q<a+s:
        t=m[q:q+4]; z,fl=struct.unpack_from('<II',m,q+4)
        if t==b'GRUP': q+=24; continue
        d=m[q+24:q+24+z]; q+=24+z; n+=1
        if fl&0x40000: d=zlib.decompress(d[4:])
        i=0
        while i+6<=len(d):
            k=d[i:i+4]; l=struct.unpack_from('<H',d,i+4)[0]; v=d[i+6:i+6+l]; i+=6+l
            if l==4:
                x=struct.unpack('<I',v)[0]
                if x in E and k not in(b'KWDA',b'KSIZ') and E[x]: sub[k+b' s']+=1; S.add(('s',x)) if k in(b'FULL',b'NNAM',b'ANAM',b'DESC') else None
                elif x in D and D[x]: sub[k+b' d']+=1; S.add(('d',x)) if k in(b'FULL',b'DESC',b'NNAM',b'ANAM') else None
    print(G,n,'records')
print(sub.most_common(20)); P={}
for t,x in S:
    en=(E if t=='s' else D)[x]; tr=(TE if t=='s' else TD).get(x,'')
    if tr and tr!=en: P.setdefault(en,tr)
print('pairs',len(P),'longest tr',sorted((len(v) for v in P.values()),reverse=True)[:5],'over 480',sum(len(v)>480 for v in P.values()))
json.dump(P,open(sp+'\\magaza.json','w',encoding='utf-8'),ensure_ascii=False)
for q in ['No Mic',"Let's Cook!",'Candy Cane Velvet Ropes','Happy Holidays Frame','RobCo Christmas Poster']: print(q,'=>',P.get(q))
