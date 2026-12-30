# recipe.py <program apk> <SNB_Data> <recipe out>: how to make the program's data files (assets/bin/Data) again from the player's own PC files.
# The recipe holds places in the PC files, and only bytes that are not in them. Read by DataFile.java.
#   "SNBR1", sources: n, (name, size, sha256); files: n, (name, size, number of ops, 1 = in the app in parts of 1 MB), ops one after another (all files in one row):
#   0 own bytes: len, bytes | 1 copy: source, at, len | 2 RGBA to RGB: source, at, pixels | 3 alpha to black RGBA: source, at, pixels
#   4 to ETC2: source, at, len, format, width, height, mips | 5 DXT1 to RGB: source, at, len, width, height
#   6 normal map (x in alpha, y in green) to RGB with z: source, at, pixels
import sys,os,re,zipfile,collections,struct,hashlib,io
import numpy as np, UnityPy
def data_files(z):
    g=collections.defaultdict(dict)
    for n in z.namelist():
        m=re.fullmatch(r'assets/bin/Data/(.+?)(?:\.split(\d+))?',n)
        if m and not m[1].startswith('Managed/') and m[1] not in KEEP: g[m[1]][int(m[2] or 0)]=n
    return {k:b''.join(z.read(p[i]) for i in sorted(p)) for k,p in sorted(g.items())}
KEEP=('boot.config','unity default resources','Resources/unity_builtin_extra')   # Unity's own, no game content
SRC=['resources.assets','resources.assets.resS','sharedassets0.assets','sharedassets0.assets.resS','globalgamemanagers.assets','globalgamemanagers.assets.resS','level0','globalgamemanagers']
_x=np.arange(256)/255*2-1; ZT=np.floor((np.sqrt(np.clip(1-_x[:,None]**2-_x[None,:]**2,0,1))*.5+.5)*255).astype(np.uint8).ravel()
G=16; MUL=np.uint64(0x9E3779B97F4A7C15)
def grams(b,step):
    n=(len(b)-G)//step+1; a=np.frombuffer(b,np.uint8); 
    w=np.lib.stride_tricks.sliding_window_view(a,8)
    p=np.arange(n)*step; f=lambda q: np.ascontiguousarray(w[q]).view('<u8')[:,0]
    with np.errstate(over='ignore'): return (f(p)*MUL)^(f(p+8)+np.uint64(0x1234567)),p
def main(apk,pc,out):
    S=[open(pc+'/'+f,'rb').read() for f in SRC]; z=zipfile.ZipFile(apk); F=data_files(z)
    T=collections.defaultdict(list); X={}
    for si,f in enumerate(SRC):
        if not f.endswith('.assets'): continue
        for o in UnityPy.load(S[si]).objects:
            if o.type.name!='Texture2D': continue
            t=o.read(); s=t.m_StreamData
            if s and s.size: r=SRC.index(os.path.basename(s.path)); a,l=s.offset,s.size
            else:
                b=bytes(t.image_data); r,l=si,len(b); a=S[si].find(b,o.byte_start)
            if l: T[t.m_Name,t.m_Width,t.m_Height].append((r,a,l,int(t.m_TextureFormat))); X.setdefault(hashlib.md5(S[r][a:a+l]).digest(),(r,a,l))
    # table of all 16 byte pieces of the small files, for everything that is not a picture
    IDX=[i for i,f in enumerate(SRC) if not f.endswith('.resS')]; hs=[];ps=[]
    for i in IDX: h,p=grams(S[i],4); hs.append(h); ps.append(p.astype(np.int64)|(i<<40))
    h=np.concatenate(hs); p=np.concatenate(ps); q=np.argsort(h,kind='stable'); h,p=h[q],p[q]
    stat=collections.Counter(); own=collections.defaultdict(list); body=io.BytesIO(); W=lambda *a: body.write(struct.pack('<%di'%len(a),*a)); files=[]
    def rest(d,a,b,tag):   # d[a:b] from pieces of the small files
        n=0; at=a; lit=a
        def flush(to):
            nonlocal n
            if to>lit: W(0,to-lit); body.write(d[lit:to]); stat['own '+tag]+=to-lit; own[tag].append((to-lit,d[lit:to])); n+=1
        if b-a>=G:
            hh,pp=grams(d[a:b],1); lo=np.searchsorted(h,hh); hit=np.zeros(len(hh),bool); ok=lo<len(h); hit[ok]=h[lo[ok]]==hh[ok]
            for k in np.flatnonzero(hit):
                x=a+int(k)
                if x<at: continue
                best=(0,0,0)
                for c in range(int(lo[k]),min(int(lo[k])+24,len(h))):
                    if h[c]!=hh[k]: break
                    si=int(p[c]>>40); sp=int(p[c]&((1<<40)-1)); s=S[si]; m=0; step=4096
                    while step:
                        while x+m+step<=b and s[sp+m:sp+m+step]==d[x+m:x+m+step]: m+=step
                        step//=2 if step>1 else step+1
                    if m>best[0]: best=(m,si,sp)
                m,si,sp=best
                if m<20: continue
                back=0
                while x-back>lit and sp-back>0 and d[x-back-1]==S[si][sp-back-1]: back+=1
                flush(x-back); W(1,si,sp-back,m+back); n+=1; stat['copied small']+=m+back; at=lit=x+m
        flush(b); return n
    for name,d in F.items():
        n=0; at=0; d=bytearray(d)
        try: obs=sorted(UnityPy.load(bytes(d)).objects,key=lambda o:o.byte_start)
        except Exception: obs=[]
        for o in obs:
            if o.type.name!='Texture2D': continue
            t=o.read(); b=bytes(t.image_data)
            if not b: continue
            f=int(t.m_TextureFormat); w,hh=t.m_Width,t.m_Height; a=bytes(d).find(b,o.byte_start,o.byte_start+o.byte_size); assert a>0
            r=X.get(hashlib.md5(b).digest()); op=None
            if r: op=(1,)+r; stat['pictures the same']+=1
            else:
                c=T.get((t.m_Name,w,hh),[])
                for r,sa,sl,sf in c:
                    s=np.frombuffer(S[r],np.uint8,sl,sa)
                    if f==3 and sf==4 and sl//4*3==len(b) and s.reshape(-1,4)[:,:3].tobytes()==b: op=(2,r,sa,sl//4); break
                    if f==3 and sf==4 and sl//4*3==len(b):
                        v=s.reshape(-1,4); m=np.stack([v[:,3],v[:,1],ZT[v[:,3].astype(int)*256+v[:,1]]],1)
                        if m.astype(np.uint8).tobytes()==b: op=(6,r,sa,sl//4); break
                    if f==4 and sf==1 and sl*4==len(b):
                        v=np.frombuffer(b,np.uint8).reshape(-1,4)
                        if (v[:,3]==s).all() and (v[:,:3]==0).all(): op=(3,r,sa,sl); break
                if not op:
                    e=[x for x in c if x[3] in(10,12,25)]
                    if len({S[x[0]][x[1]:x[1]+x[2]] for x in e})>1: stat['UNSURE '+t.m_Name]+=1
                    for r,sa,sl,sf in e:
                        if f in(34,45,47) and sl==len(b) and (sf==10)==(f!=47):
                            op=(4,r,sa,sl,sf,w,hh,t.m_MipCount)
                            if f==34:   # ETC to ETC2
                                k=[i for i in range(o.byte_start,a-3) if struct.unpack_from('<3i',d,i)[:1]==(34,) and struct.unpack_from('<i',d,i+4)[0]==t.m_MipCount]; assert len(k)==1,(t.m_Name,k); struct.pack_into('<i',d,k[0],45)
                            break
                        if f==3 and sf==10 and t.m_MipCount==1: op=(5,r,sa,sl,w,hh); break
                if not op: stat['NOT FOUND %s ours %d pc %s'%(t.m_Name,f,[x[3] for x in c])]+=1; continue
                stat['pictures op %d'%op[0]]+=1
            n+=rest(bytes(d),at,a,'Texture2D heads'); W(*op); n+=1; at=a+len(b)
        big=not re.fullmatch('[0-9a-f]{32}',name)
        if at==0 and obs and big:   # say which kinds of data the own bytes belong to
            pass
        if big:
            for o in obs:
                if o.byte_start<at: continue
                n+=rest(bytes(d),at,o.byte_start,'between'); n+=rest(bytes(d),o.byte_start,o.byte_start+o.byte_size,o.type.name); at=o.byte_start+o.byte_size
        n+=rest(bytes(d),at,len(d),('Texture2D heads' if at else max(obs,key=lambda o:o.byte_size).type.name) if obs else 'raw'); files.append((name,len(d),n)); 
    o=open(out,'wb'); s=lambda t: struct.pack('<H',len(t))+t.encode()
    o.write(b'SNBR1'+struct.pack('<i',len(SRC)))
    for f,b in zip(SRC,S): o.write(s(f)+struct.pack('<q',len(b))+hashlib.sha256(b).digest())
    o.write(struct.pack('<i',len(files)))
    for f,l,n in files: o.write(s(f)+struct.pack('<iii',l,n,any(i.endswith('/'+f+'.split0') for i in z.namelist() if '.split0' in i)))
    o.write(body.getvalue()); o.close()
    for k,v in sorted(stat.items(),key=lambda t:-t[1]): print(v,k)
    print(len(files),'files',sum(f[1] for f in files),'bytes; recipe',os.path.getsize(out)); return own
if __name__=='__main__':
    import pickle; open(os.path.splitext(sys.argv[3])[0]+'.for','w').write(hashlib.sha256(open(sys.argv[1],'rb').read()).hexdigest())
    pickle.dump(dict(main(*sys.argv[1:4])),open(sys.argv[3]+'.own.pkl','wb'))
