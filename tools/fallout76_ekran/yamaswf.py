import sys,os,json,re,struct,zlib; sp=os.environ['SPD']; sys.path.insert(0,sp); from abc76 import *
NB={n:(c,a) for c,(n,a) in OPS.items()}
def h12(s):
    a=7;b=11
    for ch in s.lower():
        c=ord(ch)
        if c<48 or c>122 or (57<c<97): continue
        a=(a*31+c)&0xffffff; b=(b*37+c)&0xffffff
    return a,b
SH=32
def shards(P):
    K={};bad=set()
    def put(e,t):
        if not re.search('[A-Za-z0-9]',e) or e.startswith('$') or e==t: return
        k=h12(e)
        if k in K and K[k][1]!=t and re.sub('[^a-z0-9]','',K[k][0].lower())!=re.sub('[^a-z0-9]','',e.lower()): bad.add(k)
        if k not in K or len(e)<len(K[k][0]): K[k]=(e,t)
    for e,t in P.items(): put(e.strip(),t.strip())
    for e,t in P.items():
        x=[q.strip() for q in e.replace('\r','').split('\n')]; y=[q.strip() for q in t.replace('\r','').split('\n')]
        if len(x)==len(y)>1:
            for q,w in zip(x,y):
                if q and w: put(q,w)
    for k in bad: K.pop(k)
    K.pop((7,11),None)
    o=['\n']*SH
    for (a,b),(e,t) in sorted(K.items()): o[a%SH]+=f'{a}_{b}\t'+t.replace('\r','').replace('\n','\u00b6').replace('\t',' ')+'\n'
    print('entries',len(K),'collisions',len(bad),'chars',sum(map(len,o))); return o
def labels(b,L):
    # sabit etiketler: DefineEditText icindeki baslangic yazisi
    n=b[8]>>3; p=8+(5+4*n+7)//8+4; o=bytearray(b[:p]); done={}
    while p<len(b):
        s=p; h=struct.unpack_from('<H',b,p)[0]; p+=2; t=h>>6; l=h&63
        if l==63: l=struct.unpack_from('<I',b,p)[0]; p+=4
        x=b[p:p+l]; p+=l
        if t==37:
            for e,w in L.items():
                for u,v in ((b'>'+e.encode()+b'<',b'>'+w.encode('utf8')+b'<'),(b'\0'+e.encode()+b'\0',b'\0'+w.encode('utf8')+b'\0')):
                    if (u[:1]==b'>' and u in x) or (u[:1]==b'\0' and x.endswith(u)): x=x.replace(u,v); done[e]=done.get(e,0)+1
            o+=struct.pack('<HI',(t<<6)|63,len(x))+x
        else: o+=b[s:p]
    print('etiket',done); return bytes(o)
def patch(f,P,sites,out,L=None):
    d,b,T,A=load(sp+f'\\swf76\\{f}.swf'); t,q,k,l,s=A[0]; raw=b[s:q+k+l]; a=ABC(raw)
    meth=[m for m,n in a.names.items() if n=='GlobalFunc$.TrimZeros'][0]
    used=[1 for bd in a.bodies.values() for _,n,v in a.dis(bd['code']) for x in v if isinstance(x,str) and x.startswith('TrimZeros#')]; assert not used
    def mn(name,kinds=(7,)):
        c=[i for i in range(1,len(a.mn)) if a.mn[i][0] in kinds and a.name(i)==name]; assert c,(f,name); return c[0]
    strs=list(a.str); new=[]
    def S(x):
        if x in strs: return strs.index(x)
        strs.append(x); new.append(x); return len(strs)-1
    GF=mn('GlobalFunc'); TZ=mn('TrimZeros')
    D=shards(P); C=[]; print({w:(a.mn[mn(w)],a.str[a.ns[a.mn[mn(w)][1]][1]]) for w in ('charAt','charCodeAt','indexOf','substr','split','join','shift','toUpperCase','toLowerCase','length')})
    def e(n,*v): C.append((n,v))
    def call(n,argc): e('callproperty',mn(n),argc)
    # yerel: 1 s, 2 h1, 3 i, 4 h2, 5 low, 6 c/konum, 7 sonuc, 8 tablo, 9 anahtar
    e('getlocal_0'); e('pushscope')
    for i_ in(6,): e('pushbyte',0); e('convert_i'); e('setlocal',i_)
    for i_ in(3,4): e('pushbyte',0); e('convert_i'); e('setlocal',i_)
    e('pushbyte',0); e('convert_i'); e('setlocal_2')
    for i_ in(5,7,9): e('pushstring',S('')); e('coerce_s'); e('setlocal',i_)
    e('pushstring',S('')); e('coerce_a'); e('setlocal',8)
    e('getlocal_1'); e('iffalse','ORJ')
    e('getlocal_1'); e('pushbyte',0); call('charAt',1); e('pushstring',S('$')); e('ifeq','ORJ')
    e('getlocal_1'); call('toLowerCase',0); e('coerce_s'); e('setlocal',5)
    e('pushbyte',7); e('convert_i'); e('setlocal_2'); e('pushbyte',11); e('convert_i'); e('setlocal',4); e('pushbyte',0); e('convert_i'); e('setlocal_3'); e('jump','KOS')
    e('@','DON'); e('label'); e('getlocal',5); e('getlocal_3'); call('charCodeAt',1); e('convert_i'); e('setlocal',6)
    e('getlocal',6); e('pushbyte',48); e('iflt','SON'); e('getlocal',6); e('pushbyte',122); e('ifgt','SON'); e('getlocal',6); e('pushbyte',57); e('ifle','KUL'); e('getlocal',6); e('pushbyte',97); e('iflt','SON')
    e('@','KUL')
    for loc,mul in((2,31),(4,37)):
        e('getlocal',loc); e('pushbyte',mul); e('multiply'); e('getlocal',6); e('add'); e('pushbyte',1); e('pushbyte',24); e('lshift'); e('decrement'); e('bitand'); e('convert_i'); e('setlocal',loc)
    e('@','SON'); e('getlocal_3'); e('increment_i'); e('setlocal_3')
    e('@','KOS'); e('getlocal_3'); e('getlocal',5); e('getproperty',mn('length')); e('iflt','DON')
    e('pushstring',S('')); e('setlocal',8)
    for i in range(SH):
        e('getlocal_2'); e('pushbyte',SH); e('modulo'); e('pushbyte',i); e('ifne',f'T{i}'); e('pushstring',S(D[i])); e('coerce_a'); e('setlocal',8); e('jump','ARA'); e('@',f'T{i}')
    e('@','ARA'); e('pushstring',S('\n')); e('getlocal_2'); e('add'); e('pushstring',S('_')); e('add'); e('getlocal',4); e('add'); e('pushstring',S('\t')); e('add'); e('coerce_s'); e('setlocal',9)
    e('getlocal',8); e('coerce_s'); e('getlocal',9); call('indexOf',1); e('convert_i'); e('setlocal',6)
    e('getlocal',6); e('pushbyte',0); e('iflt','YOK')
    e('getlocal',6); e('getlocal',9); e('getproperty',mn('length')); e('add'); e('convert_i'); e('setlocal',6)
    e('getlocal',8); e('coerce_s'); e('getlocal',6); e('getlocal',8); e('coerce_s'); e('pushstring',S('\n')); e('getlocal',6); call('indexOf',2); e('getlocal',6); e('subtract'); call('substr',2)
    e('pushstring',S('\u00b6')); call('split',1); e('pushstring',S('\n')); call('join',1); e('coerce_s'); e('setlocal',7)
    e('getlocal_1'); e('getlocal_1'); call('toUpperCase',0); e('ifne','VER')
    e('getlocal_1'); e('getlocal',5); e('ifeq','VER') # harfsiz metin
    for x,y in(('i','İ'),('ı','I')): e('getlocal',7); e('pushstring',S(x)); call('split',1); e('pushstring',S(y)); call('join',1); e('coerce_s'); e('setlocal',7)
    e('getlocal',7); call('toUpperCase',0); e('coerce_s'); e('setlocal',7)
    e('@','VER'); e('getlocal',7); e('returnvalue')
    # butun metin yoksa satir satir
    e('@','YOK'); e('getlocal_1'); e('pushstring',S('\n')); call('indexOf',1); e('pushbyte',0); e('iflt','ORJ')
    e('getlocal_1'); e('pushstring',S('\n')); call('split',1); e('coerce_a'); e('setlocal',8); e('pushstring',S('')); e('setlocal',7); e('pushbyte',0); e('convert_i'); e('setlocal_3'); e('jump','K2')
    e('@','D2'); e('label'); e('getlocal_3'); e('pushbyte',0); e('ifle','A2'); e('getlocal',7); e('pushstring',S('\n')); e('add'); e('coerce_s'); e('setlocal',7); e('@','A2')
    e('getlocal',7); e('getlocal_0'); e('getlocal',8); call('shift',0); e('callproperty',TZ,1); e('add'); e('coerce_s'); e('setlocal',7); e('getlocal_3'); e('increment_i'); e('setlocal_3')
    e('@','K2'); e('getlocal',8); e('getproperty',mn('length')); e('pushbyte',0); e('ifgt','D2'); e('getlocal',7); e('returnvalue')
    e('@','ORJ'); e('getlocal_1'); e('returnvalue')
    def asm(C):
        pos={};p=0;enc=[]
        for n,v in C:
            if n=='@': pos[v[0]]=p; enc.append(None); continue
            c,ar=NB[n]; z=1
            if ar=='s': z=4
            else:
                for x,y in zip(ar,v): z+=1 if x in'bB' else len(eu(y))
            enc.append((c,ar,v,p+z)); p+=z
        o=b''
        for q_ in enc:
            if q_ is None: continue
            c,ar,v,end=q_; o+=bytes([c])
            for x,y in zip(ar,v): o+=(pos[y]-end).to_bytes(3,'little',signed=True) if x=='s' else bytes([y]) if x in'bB' else eu(y)
        assert len(o)==p; return o
    tcode=asm(C); bodies={}
    call_=bytes([0x60])+eu(GF)+bytes([0x2b,0x46])+eu(TZ)+eu(1)
    for m in {x for x,_ in sites}:
        bd=a.bodies[m]; code=bd['code']; I=a.dis(code); ends={}; R_=R(code); allq=[]
        # yonerge sinirlari (debug dahil)
        while R_.p<len(code):
            z=R_.p; c=R_.u8(); n,ar=OPS[c]
            for x in ar:
                if x in'uMSIUD': R_.u()
                elif x in'bB': R_.u8()
                elif x=='s': R_.s24()
                elif x=='L': R_.s24(); [R_.s24() for _ in range(R_.u()+1)]
                elif x=='Q': R_.u8();R_.u();R_.u8();R_.u()
            allq.append((z,R_.p,n))
        E={z:y for z,y,_ in allq}; ins=set()
        for mm,off in sites:
            if mm==m: assert off in E,(m,off); ins.add(E[off])
        mp={};p=0
        for z,y,n in allq+[(len(code),len(code),'')]:
            # atlama hedefi eklemenin onune gelmemeli: hedef eski konumsa ekleme atlanir
            if z in ins: mp[('e',z)]=p; p+=len(call_)
            mp[z]=p; p+=y-z
        o=b''
        for z,y,n in allq:
            if z in ins: o+=call_
            c=code[z:y]
            if OPS[c[0]][1]=='s': tg=y+int.from_bytes(c[1:4],'little',signed=True); assert tg not in ins or n=='',('hedef',m,tg); c=c[:1]+(mp[tg]-(mp[z]+4)).to_bytes(3,'little',signed=True)
            elif c[0]==0x1b:
                rr=R(c,1); tg=[z+rr.s24()]; cnt=rr.u(); tg+=[z+rr.s24() for _ in range(cnt+1)]; assert not set(tg)&ins; dd=[(mp[g_]-mp[z]).to_bytes(3,'little',signed=True) for g_ in tg]; c=c[:1]+dd[0]+eu(cnt)+b''.join(dd[1:])
            o+=c
        assert not bd['ex'],m; bodies[m]=(o,bd)
        x=a.dis(o); assert [i[1] for i in x if i[1] not in('swap',)]
    bodies[meth]=(tcode,a.bodies[meth])
    r=R(raw,a.p_bodies); n=r.u(); nb=eu(n)
    for m in a.border:
        bd=a.bodies[m]; code=bd['code']; mx,loc=bd['max'],bd['loc']; ex=bd['ex']
        if m in bodies: code=bodies[m][0]; mx=mx+3 if m!=meth else 10; loc=loc if m!=meth else 10
        if m==meth: ex=[]
        nb+=eu(m)+eu(mx)+eu(loc)+eu(bd['isd'])+eu(bd['msd'] if m!=meth else max(bd['msd'],bd['isd']+2))+eu(len(code))+code+eu(len(ex))+b''.join(eu(y) for z in ex for y in z)+bd['tr']
    ns=raw[:a.p_str]+eu(len(strs))+b''.join((lambda z:eu(len(z))+z)(x.encode('utf8')) for x in strs[1:])  # yeni havuz
    # p_str sayacin SONRASI degil oncesi
    na=ns+raw[a.p_str_end:a.p_bodies]+nb; chk=ABC(na); assert len(chk.bodies)==len(a.bodies)
    for m in a.border:
        if m not in bodies: assert chk.bodies[m]['code']==a.bodies[m]['code']
    body=b[q+k:s]+na; nt=struct.pack('<HI',(82<<6)|63,len(body))+body; nbuf=b[:q]+nt+b[q+k+l:]; nbuf=labels(nbuf,L) if L else nbuf; nbuf=nbuf[:4]+struct.pack('<I',len(nbuf))+nbuf[8:]
    open(out,'wb').write(b'C'+nbuf[1:8]+zlib.compress(nbuf[8:],9)); load(out); print(f,'ok',os.path.getsize(out)); return chk,meth
def run(a,m,s):  # kucuk yorumlayici: yalniz bu islev
    code=a.bodies[m]['code']; I=a.dis(code); at={q:i for i,(q,_,_) in enumerate(I)}; L={0:'G',1:s}; st=[]; i=0; n_=0
    def J(v): return at[int(v[0][2:])]
    def st_(x): return str(x)
    while True:
        q,n,v=I[i]; i+=1; n_+=1
        if n.startswith('getlocal'): st.append(L[v[0] if v else int(n[-1])])
        elif n.startswith('setlocal'): L[v[0] if v else int(n[-1])]=st.pop()
        elif n in('pushscope',): st.pop()
        elif n in('label','coerce_s','coerce_a','convert_i'): pass
        elif n=='pushbyte': st.append(v[0])
        elif n=='pushstring': st.append(eval(v[0]))
        elif n=='jump': i=J(v)
        elif n=='iffalse':
            if not st.pop(): i=J(v)
        elif n in('ifeq','ifne','iflt','ifle','ifgt'):
            y=st.pop();x=st.pop()
            if {'ifeq':x==y,'ifne':x!=y,'iflt':n=='iflt' and x<y,'ifle':n=='ifle' and x<=y,'ifgt':n=='ifgt' and x>y}[n]: i=J(v)
        elif n=='add': y=st.pop();x=st.pop(); st.append(x+y if type(x)==type(y) else str(x)+str(y))
        elif n in('subtract','multiply','modulo','lshift','bitand'): y=st.pop();x=st.pop(); st.append({'subtract':x-y,'multiply':x*y,'modulo':x%y if y>0 else 0,'lshift':x<<y if 0<=y<64 else 0,'bitand':x&y}[n])
        elif n=='decrement': st.append(st.pop()-1)
        elif n=='increment_i': st.append(st.pop()+1)
        elif n=='getproperty': st.append(len(st.pop()))
        elif n=='callproperty':
            g=[st.pop() for _ in range(v[1])][::-1]; o=st.pop(); w=v[0].split('#')[0]
            st.append({'charAt':lambda:o[g[0]:g[0]+1],'toLowerCase':lambda:o.lower(),'toUpperCase':lambda:o.upper(),'charCodeAt':lambda:ord(o[g[0]]),'indexOf':lambda:o.find(*g),'substr':lambda:o[g[0]:g[0]+g[1]],'split':lambda:o.split(g[0]),'join':lambda:g[0].join(o),'shift':lambda:o.pop(0),'TrimZeros':lambda:run(a,m,g[0])}[w]())
        elif n=='returnvalue': assert len(st)==1; return st.pop()
        else: raise Exception(n)
