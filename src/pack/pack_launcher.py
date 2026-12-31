# pack_launcher.py <full app of the port> <shaders.bin> <out apk>: program of the port + launcher + shaders, without the game's packs.
# The app for players also leaves out the program's data files (the game's own pictures): out/recipe.bin (recipe.py) makes them on the phone. The small test app keeps them.
import sys,os,re,json,zipfile,hashlib,subprocess,glob,shutil
apk,shaders,out=sys.argv[1:4]; REL=sys.argv[4:]==['release']  # for players: own name (installs beside the private one), no debugging
TEST=len(sys.argv)>4 and sys.argv[4]=='controls'  # the small app for trying the touch controls: its icon starts the game itself (PortTest.cs)
H=os.path.dirname(os.path.abspath(__file__)).replace('\\','/'); O=H+'/../out/pack'; VERSION,NAME,PACKAGE=(int(sys.argv[5]),'test '+sys.argv[5],'local.sanabiport.controls') if TEST else (4,'0.4.0','io.github.kkristpass.sanabi' if REL else 'local.sanabiport.launcher')
P='C:/Program Files/Unity/Hub/Editor/2019.4.41f2/Editor/Data/PlaybackEngines/AndroidPlayer'; T=P+'/SDK/build-tools/30.0.2/'; JAR=P+'/SDK/platforms/android-30/android.jar'; JH=P+'/OpenJDK'; env=dict(os.environ,JAVA_HOME=JH)
def run(*a):
    r=subprocess.run(a,capture_output=True,text=True,env=env)
    if r.returncode: sys.exit('FAILED %s\n%s%s'%(a[0],r.stdout[-3000:],r.stderr[-3000:]))
    return r.stdout
shutil.rmtree(O,True); [os.makedirs(O+d) for d in ('/classes','/dex')]
z=zipfile.ZipFile(apk); bid=re.search(r'"([0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12})"',run(T+'aapt.exe','dump','xmltree',apk,'AndroidManifest.xml'))[1]
src=glob.glob(H+'/src/**/*.java',recursive=True)+glob.glob(H+'/../java/**/*.java',recursive=True)
UC=P+'/Variations/il2cpp/Release/Classes/classes.jar'; os.makedirs(O+'/unity'); run(JH+'/bin/javac.exe','-encoding','UTF-8','-nowarn','-source','8','-target','8','-bootclasspath',JAR,'-cp',UC,'-d',O+'/unity',P+'/Source/com/unity3d/player/UnityPlayerActivity.java')
run(JH+'/bin/javac.exe','-encoding','UTF-8','-nowarn','-source','8','-target','8','-bootclasspath',JAR,'-cp',UC+';'+O+'/unity','-d',O+'/classes',*src)
# the player's own graphics driver on Snapdragon phones
NATIVE=['libhook_impl.so','libmain_hook.so','libportdriver.so']; r=subprocess.run(['C:/Program Files/Git/bin/bash.exe',H+'/../native/build.sh',os.path.abspath(O).replace('\\','/')+'/native'],capture_output=True,text=True)
if r.returncode: sys.exit('FAILED native\n'+r.stdout[-2000:]+r.stderr[-3000:])
run(JH+'/bin/java.exe','-cp',T+'lib/d8.jar','com.android.tools.r8.D8','--release','--min-api','29','--lib',JAR,'--output',O+'/dex',*glob.glob(O+'/classes/**/*.class',recursive=True))
m=open(H+'/AndroidManifest.xml',encoding='utf-8').read().replace('@BUILD_ID@',bid).replace('@PACKAGE@',PACKAGE).replace('@DEV@\n','').replace('@DEBUG@','' if REL else ' android:debuggable="true"'); assert '@' not in re.sub(r'"@[^"]*"','',m); 
if TEST:
    f=re.search(r'\s*<intent-filter>.*?</intent-filter>',m,re.S)[0]; m=re.sub(r'<!-- own process.*?(?=<!-- the same settings as)','',m,flags=re.S)
    m=m.replace('android:exported="false">\n            <meta-data android:name="unityplayer','android:exported="true" android:label="SANABI controls">'+f+'\n            <meta-data android:name="unityplayer',1).replace('android:exported="false"','android:exported="true"').replace('local.sanabiport.game','local.sanabiport.controls.game'); assert m.count('<intent-filter>')==1 and 'LauncherActivity' not in m
open(O+'/AndroidManifest.xml','w',encoding='utf-8').write(m)
run(T+'aapt2.exe','compile','--dir',H+'/res','-o',O+'/res.zip')
run(T+'aapt2.exe','link','-o',O+'/base.apk','-I',JAR,'--manifest',O+'/AndroidManifest.xml','--version-code',str(VERSION),'--version-name',NAME,'--min-sdk-version','29','--target-sdk-version','30',*([] if REL else ['--debug-mode']),O+'/res.zip')
r=open(shaders,'rb').read(); s=json.loads(z.read('assets/aa/settings.json')); l=s['m_CatalogLocations']; assert len(l)==1 and l[0]['m_InternalId'].endswith('RuntimePath}/catalog.json'); l[0]['m_InternalId']='{UnityEngine.Application.persistentDataPath}/catalog.json'
if TEST: l[0]['m_InternalId']='/data/data/'+PACKAGE+'/files/catalog.json'
A={'assets/launcher/shaders.bin':r,'assets/launcher/shaders.id':hashlib.sha256(r).hexdigest().encode()+b'\n','assets/launcher/licences.txt':open(H+'/licences.txt','rb').read(),'assets/aa/settings.json':json.dumps(s,separators=(',',':')).encode()}
if not TEST:
    from recipe import KEEP,data_files; q=open(H+'/../out/recipe.bin','rb').read(); assert open(H+'/../out/recipe.for').read()==hashlib.sha256(open(apk,'rb').read()).hexdigest(),'recipe is for another program'
    M='assets/bin/Data/Managed/'; A['assets/launcher/program.txt']=''.join('%s %d %s\n'%(i.filename[len(M):],i.file_size,hashlib.sha256(z.read(i)).hexdigest()) for i in z.infolist() if i.filename.startswith(M) and not i.is_dir()).encode()
    A['assets/launcher/recipe.bin']=q; A['assets/launcher/recipe.id']=hashlib.sha256(q).hexdigest().encode()+b'\n'; A['assets/launcher/build.id']=bid.encode()+b'\n'
D=(1981,1,1,1,1,2); un=O+'/unsigned.apk'; n=0; left=[]
with zipfile.ZipFile(un,'w') as o:
    def add(name,b,stored=False): t=zipfile.ZipInfo(name,D); t.compress_type=zipfile.ZIP_STORED if stored else zipfile.ZIP_DEFLATED; o.writestr(t,b)
    b=zipfile.ZipFile(O+'/base.apk')
    for i in b.infolist(): add(i.filename,b.read(i),i.filename=='resources.arsc')
    for i in z.infolist():
        f=i.filename
        if re.fullmatch(r'classes\d*\.dex',f): n+=1; add(f,z.read(i))
        elif not TEST and f.startswith('assets/bin/Data/') and not f.startswith(M) and f[16:] not in KEEP: pass
        elif f.startswith('lib/') or f.startswith('assets/bin/'): add(f,z.read(i),i.compress_type==zipfile.ZIP_STORED)
        elif not f.startswith(('assets/aa/','META-INF/','res/')) and f not in('AndroidManifest.xml','resources.arsc'): left.append(f)
    for f in NATIVE: assert 'lib/arm64-v8a/'+f not in z.namelist(); add('lib/arm64-v8a/'+f,open(O+'/native/'+f,'rb').read())
    d=os.listdir(O+'/dex'); assert d==['classes.dex'],d; add('classes%d.dex'%(n+1),open(O+'/dex/classes.dex','rb').read())
    for k,v in A.items(): add(k,v)
if os.path.exists(out): os.remove(out)
run(T+'zipalign.exe','-p','4',un,out)
# the app for players has its own key, which is kept outside this folder (SANABI_KEY: folder with sanabi-release.p12 and password.txt)
KEY=os.environ.get('SANABI_KEY',os.path.expanduser('~/sanabi-signing-key')); SIGN=['--ks',KEY+'/sanabi-release.p12','--ks-key-alias','sanabi','--ks-pass','file:'+KEY+'/password.txt'] if REL else ['--ks',os.path.expanduser('~/.android/debug.keystore'),'--ks-pass','pass:android']
run(JH+'/bin/java.exe','-jar',T+'lib/apksigner.jar','sign',*SIGN,out)
run(JH+'/bin/java.exe','-jar',T+'lib/apksigner.jar','verify',out)
print('build id',bid,'| left out',left,'|',os.path.getsize(out)//1000,'KB'); print(run(T+'aapt.exe','dump','badging',out)[:600])
