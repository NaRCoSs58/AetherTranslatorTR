import struct,zlib,sys
OPS={}
def _o(s):
    for x in s.split():
        c,n,*a=x.split(':'); OPS[int(c,16)]=(n,a[0] if a else '')
_o('''01:bkpt 02:nop 03:throw 04:getsuper:u 05:setsuper:u 06:dxns:u 07:dxnslate 08:kill:u 09:label 0c:ifnlt:s 0d:ifnle:s 0e:ifngt:s 0f:ifnge:s 10:jump:s 11:iftrue:s 12:iffalse:s 13:ifeq:s 14:ifne:s 15:iflt:s 16:ifle:s 17:ifgt:s 18:ifge:s 19:ifstricteq:s 1a:ifstrictne:s 1b:lookupswitch:L 1c:pushwith 1d:popscope 1e:nextname 1f:hasnext 20:pushnull 21:pushundefined 23:nextvalue 24:pushbyte:b 25:pushshort:u 26:pushtrue 27:pushfalse 28:pushnan 29:pop 2a:dup 2b:swap 2c:pushstring:S 2d:pushint:I 2e:pushuint:U 2f:pushdouble:D 30:pushscope 31:pushnamespace:u 32:hasnext2:uu 35:li8 36:li16 37:li32 38:lf32 39:lf64 3a:si8 3b:si16 3c:si32 3d:sf32 3e:sf64 40:newfunction:u 41:call:u 42:construct:u 43:callmethod:uu 44:callstatic:uu 45:callsuper:Mu 46:callproperty:Mu 47:returnvoid 48:returnvalue 49:constructsuper:u 4a:constructprop:Mu 4c:callproplex:Mu 4e:callsupervoid:Mu 4f:callpropvoid:Mu 50:sxi1 51:sxi8 52:sxi16 53:applytype:u 55:newobject:u 56:newarray:u 57:newactivation 58:newclass:u 59:getdescendants:M 5a:newcatch:u 5d:findpropstrict:M 5e:findproperty:M 5f:finddef:M 60:getlex:M 61:setproperty:M 62:getlocal:u 63:setlocal:u 64:getglobalscope 65:getscopeobject:B 66:getproperty:M 68:initproperty:M 6a:deleteproperty:M 6c:getslot:u 6d:setslot:u 6e:getglobalslot:u 6f:setglobalslot:u 70:convert_s 71:esc_xelem 72:esc_xattr 73:convert_i 74:convert_u 75:convert_d 76:convert_b 77:convert_o 78:checkfilter 80:coerce:M 82:coerce_a 85:coerce_s 86:astype:M 87:astypelate 89:coerce_o 90:negate 91:increment 92:inclocal:u 93:decrement 94:declocal:u 95:typeof 96:not 97:bitnot a0:add a1:subtract a2:multiply a3:divide a4:modulo a5:lshift a6:rshift a7:urshift a8:bitand a9:bitor aa:bitxor ab:equals ac:strictequals ad:lessthan ae:lessequals af:greaterthan b0:greaterequals b1:instanceof b2:istype:M b3:istypelate b4:in c0:increment_i c1:decrement_i c2:inclocal_i:u c3:declocal_i:u c4:negate_i c5:add_i c6:subtract_i c7:multiply_i d0:getlocal_0 d1:getlocal_1 d2:getlocal_2 d3:getlocal_3 d4:setlocal_0 d5:setlocal_1 d6:setlocal_2 d7:setlocal_3 ef:debug:Q f0:debugline:u f1:debugfile:S''')
class R:
    def __init__(s,b,p=0): s.b=b; s.p=p
    def u8(s): s.p+=1; return s.b[s.p-1]
    def u(s):
        r=0
        for i in range(5):
            c=s.b[s.p]; s.p+=1; r|=(c&127)<<(7*i)
            if c<128: break
        return r&0xffffffff
    def s24(s): v=int.from_bytes(s.b[s.p:s.p+3],'little',signed=True); s.p+=3; return v
def eu(v):
    o=b''
    while True:
        c=v&127; v>>=7
        if v: o+=bytes([c|128])
        else: return o+bytes([c])
class ABC:
    def __init__(s,b):
        r=R(b); s.b=b; s.ver=b[:4]; r.p=4
        def pool(f):
            n=r.u(); return [None]+[f() for _ in range(max(0,n-1))]
        s.ints=pool(r.u); s.uints=pool(r.u)
        def d(): r.p+=8; return struct.unpack('<d',b[r.p-8:r.p])[0]
        s.dbl=pool(d); s.p_str=r.p
        def st(): n=r.u(); r.p+=n; return b[r.p-n:r.p].decode('utf8','replace')
        s.str=pool(st); s.p_str_end=r.p
        s.ns=pool(lambda:(r.u8(),r.u())); s.nss=pool(lambda:[r.u() for _ in range(r.u())]); s.p_mn=r.p
        def mn():
            k=r.u8()
            if k in(7,0xd): return (k,r.u(),r.u())
            if k in(0xf,0x10): return (k,r.u())
            if k in(0x11,0x12): return (k,)
            if k in(9,0xe): return (k,r.u(),r.u())
            if k in(0x1b,0x1c): return (k,r.u())
            if k==0x1d: q=r.u(); return (k,q,[r.u() for _ in range(r.u())])
            raise Exception(hex(k))
        s.mn=pool(mn); s.p_mn_end=r.p
        s.meth=[]
        for _ in range(r.u()):
            pc=r.u(); rt=r.u(); pt=[r.u() for _ in range(pc)]; nm=r.u(); fl=r.u8()
            if fl&8:
                for _ in range(r.u()): r.u(); r.u8()
            if fl&0x80: [r.u() for _ in range(pc)]
            s.meth.append((pc,rt,pt,fl))
        for _ in range(r.u()):
            r.u(); n=r.u(); [r.u() for _ in range(2*n)]
        s.names={}
        def traits(own):
            o=[]
            for _ in range(r.u()):
                n=r.u(); k=r.u8(); t=k&15; a=r.u(); c=r.u(); v=None
                if t in(0,6):
                    if c is not None: v=r.u()
                    if v: r.u8()
                if t in(1,2,3): s.names[c]=own+'.'+s.name(n)+('' if t==1 else ':get' if t==2 else ':set')
                if k&0x40: [r.u() for _ in range(r.u())]
                o.append((n,t,a,c,v))
            return o
        nc=r.u(); s.inst=[]
        for _ in range(nc):
            n=r.u(); sp=r.u(); fl=r.u8()
            if fl&8: r.u()
            [r.u() for _ in range(r.u())]; ii=r.u(); s.names[ii]=s.name(n)+'.<init>'; s.inst.append((n,sp,traits(s.name(n)),ii))
        s.stat=[]
        for i in range(nc):
            ci=r.u(); s.names[ci]=s.name(s.inst[i][0])+'.<cinit>'; s.stat.append(traits(s.name(s.inst[i][0])+'$'))
        for j in range(r.u()): si=r.u(); s.names[si]=f'script{j}'; traits('script')
        s.p_bodies=r.p; s.bodies={}; s.border=[]
        for _ in range(r.u()):
            q=r.p; m=r.u(); mst=r.u(); lc=r.u(); isd=r.u(); msd=r.u(); cl=r.u(); cp=r.p; r.p+=cl; ex0=r.p
            ex=[tuple(r.u() for _ in range(5)) for _ in range(r.u())]; tr0=r.p; traits('act'); s.bodies[m]=dict(start=q,max=mst,loc=lc,isd=isd,msd=msd,code=b[cp:cp+cl],ex=ex,tr=b[tr0:r.p]); s.border.append(m)
        assert r.p==len(b),(r.p,len(b))
    def name(s,i):
        if not i: return '*'
        m=s.mn[i]
        if m[0] in(7,0xd): return s.str[m[2]] or ''
        if m[0] in(9,0xe): return s.str[m[1]] or ''
        if m[0]in(0xf,0x10): return s.str[m[1]]
        if m[0]==0x1d: return s.name(m[1])+'<>'
        return '[rt]'
    def dis(s,code):
        r=R(code); o=[]
        while r.p<len(code):
            q=r.p; c=r.u8(); n,a=OPS.get(c,(hex(c),'')); v=[]
            for x in a:
                if x=='u': v.append(r.u())
                elif x=='M': i=r.u(); v.append(f'{s.name(i)}#{i}')
                elif x=='S': v.append(repr(s.str[r.u()]))
                elif x=='I': v.append(s.ints[r.u()])
                elif x=='U': v.append(s.uints[r.u()])
                elif x=='D': v.append(s.dbl[r.u()])
                elif x in 'bB': v.append(r.u8())
                elif x=='s': d=r.s24(); v.append('->%d'%(r.p+d))
                elif x=='L': d=r.s24(); v.append('L'); [r.s24() for _ in range(r.u()+1)]
                elif x=='Q': r.u8(); r.u(); r.u8(); r.u()
            if n not in('debug','debugline','debugfile'): o.append((q,n,v))
        return o
def load(p):
    d=open(p,'rb').read(); b=d if d[:1]==b'F' else b'F'+d[1:8]+zlib.decompress(d[8:]); n=b[8]>>3; q=8+(5+4*n+7)//8+4; T=[]
    while q<len(b):
        h=struct.unpack_from('<H',b,q)[0]; l=h&63; k=2
        if l==63: l=struct.unpack_from('<I',b,q+2)[0]; k=6
        T.append((h>>6,q,k,l)); q+=k+l
        if h>>6==0: break
    A=[(t,q,k,l,b.index(b'\0',q+k+4)+1) for t,q,k,l in T if t==82]
    return d,b,T,A
