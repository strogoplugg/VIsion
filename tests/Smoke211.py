from pathlib import Path
import subprocess,uuid
root=Path(__file__).resolve().parents[1]
test=root/'.baseline211'/('test-'+uuid.uuid4().hex[:6])
test.mkdir(parents=True)
src=root/'src'
s=(src/'Launcher.cs').read_text(encoding='utf-8-sig')
def sub(a,b,c):
 global s
 i=s.index(a);j=s.index(b,i);s=s[:i]+c+s[j:]
sub('_dataDir = Path.Combine(Environment.','            _social = new SocialService','''_dataDir=_rootDir;
            _cfgPath=Path.Combine(_dataDir,"test.json");
            _cfg.AppDataDir=_rootDir;
            _cfg.VodkaDir=_rootDir;
            _radminIp="127.0.0.1";Palette();
''')
sub('            // Ensure current working','            Title = "GTA VI','')
sub('            TryAutoLogin();','        private void ApplyDarkThemeResources()',r'''        }
        static void Assert(bool ok,string msg){if(!ok)throw new Exception(msg);}
        public void Test211(){
         var old=_json.Deserialize<LauncherConfig>("{}");
         Assert(old.EnableDiscordRpc&&!old.EnableGameBoost&&!old.RunAtLogin&&!old.CloseToTray,"defaults");
         string dir=Path.Combine(_dataDir,"data");Directory.CreateDirectory(dir);
         string file=Path.Combine(dir,"settings.ini");
         File.WriteAllText(file,"[Video]\r\n  frame_rate = 60  ; test\r\nother = keep\r\n");
         ForkFiles.Write(file,new Dictionary<string,string>{{"frame_rate","90"},{"ultrawide","1"}});
         Assert(File.ReadAllText(file).Contains("  frame_rate = 90  ; test")&&File.Exists(file+".bak")&&ForkFiles.Read(file)["other"]=="keep","INI");
         for(int n=0;n<12;n++){Backup(dir);Thread.Sleep(5);}
         var files=Directory.GetFiles(Path.Combine(_dataDir,"save-backups"),"*.zip");Assert(files.Length==10,"rotation");
         ForkFiles.Restore(dir,files[0]);Assert(File.Exists(file),"restore");
         try{ForkFiles.Root(dir,"../a");throw new Exception("unsafe zip");}catch(InvalidDataException){}
         var release=_json.Deserialize<Release211>("{\"tag_name\":\"abc\",\"assets\":[{\"name\":\"vodka-win64.zip\",\"browser_download_url\":\"https://github.com/skuza-oss/vodka/releases/download/v0.8.1/vodka-win64.zip\"}]}");
         Assert(WinAsset(release).EndsWith("vodka-win64.zip"),"asset");
         Console.WriteLine("Config + INI + saves + release selection OK");
         foreach(var kind in new[]{"VODKA","VIctory Bogdy","PengVIn","Larpcity","Friendzone"}){
          var path=Path.Combine(_rootDir,"fork"+kind);Directory.CreateDirectory(path);_cfg.VodkaDir=path;
          File.WriteAllText(Path.Combine(path,kind=="VODKA"?"vodka.exe":kind=="VIctory Bogdy"?"bogdy.exe":kind=="PengVIn"?"pengvin.exe":"larp.exe"),"");
          Assert(ForkKind()==kind,"fork "+kind);
          var json=JsonPath();
          if(!String.IsNullOrEmpty(json)){
           Directory.CreateDirectory(Path.GetDirectoryName(json));
           File.WriteAllText(json,kind=="VODKA"?"{\"launch\":{\"frameGen\":true,\"skipIntro\":true,\"dlssInt8\":true}}":"{\"ray_tracing\":\"high\"}");
          }
          if(kind=="PengVIn")File.WriteAllText(Path.Combine(path,"config.toml"),"frame_warp = 1");
          string g=Path.Combine(path,@"data\7952987A\settings.ini");Directory.CreateDirectory(Path.GetDirectoryName(g));
          File.WriteAllText(g,"frame_rate=75\nmotion_blur=1\n");
          string source;var prefs=ReadVideo(out source);
          Assert(prefs["frame_rate"]=="75"&&source.Contains(g),source);
          if(kind=="VODKA")Assert(prefs["skip_intro"]=="True"&&prefs["frame_generation"]=="True"&&prefs["dlss_int8"]=="True","vodka");
          if(kind=="VIctory Bogdy")Assert(prefs["rt"]=="high","victory");
          if(kind=="PengVIn")Assert(prefs["frame_warp"]=="1","toml");
          Mirror(prefs);var psi=new ProcessStartInfo{UseShellExecute=false};ApplyVideo(psi);
          Assert(psi.EnvironmentVariables["LARP_FRAME_RATE"]=="75"&&psi.EnvironmentVariables["LARP_MOTION_BLUR"]=="1","env");
          string a=SaveDir();_cfg.SaveSlot=1;string b=SaveDir();_cfg.SaveSlot=2;string c=SaveDir();_cfg.SaveSlot=0;
          Assert(a!=b&&a!=c&&b!=c,"slots");
         }
         Console.WriteLine("Five fork fixtures + env + slots OK");
         string mdir=GetActiveModsDir();File.WriteAllText(Path.Combine(mdir,"sample.asi"),"test");File.WriteAllText(Path.Combine(mdir,"off.dll.disabled"),"ignore");
         Assert(!Pack211.Valid("../hack.dll")&&!Pack211.Valid("C:stream.dll")&&!Pack211.Valid("x.dll:ads.asi")&&Pack211.Scan(mdir).Count==1,"mods");
         _social.CurrentHost=()=>new HostInfo{players=3,capacity=10,title="Test",uptime=100};
         _social.Incoming=(m,ip)=>m.message=="Привет";
         var server=new TcpListener(IPAddress.Loopback,0);server.Start();
         string hub="http://127.0.0.1:"+((IPEndPoint)server.LocalEndpoint).Port;
         var t=new Thread(()=>{for(int j=0;j<5;j++)_social.HandleClient(server.AcceptTcpClient());});t.IsBackground=true;t.Start();
         Assert(Pack211.Fetch(hub+"/api/host/status").Contains("players"),"status");
         Assert(Pack211.Fetch(hub+"/api/host/mods").Contains("sample.asi"),"manifest");
         Assert(Pack211.Fetch(hub+"/api/host/modfile?name=sample.asi")=="test","file");
         try{Pack211.Fetch(hub+"/api/host/modfile?name=..%2Fsample.asi");throw new Exception("traversal");}catch(WebException){}
         Assert(Pack211.Fetch(hub+"/api/chat/send","{\"message\":\"Привет\"}")=="true","chat");
         server.Stop();Console.WriteLine("HTTP loopback 5 checks OK");
         foreach(string lang in new[]{"ru","en","uk"}){
          L.Lang=lang;
          foreach(string theme in Themes){
           _cfg.UiTheme=theme;Palette();Resources.MergedDictionaries.Clear();ApplyDarkThemeResources();BuildUi();
           var content=(FrameworkElement)Content;content.Resources=Resources;
           for(int i=0;i<7;i++){SelectPage(i);content.Measure(new Size(1160,780));content.Arrange(new Rect(0,0,1160,780));content.UpdateLayout();}
           Assert(_pages.Count==7,"pages");GC.Collect();
          }
          Console.WriteLine(lang+" 5 themes x 7 tabs OK");
         }
        }
''')
s=s.replace('app.Run(new MainWindow());','try{new MainWindow().Test211();}catch(Exception e){Console.WriteLine(e);Environment.ExitCode=1;}').replace('if (_portwatchCatalog == null) LoadPortWatchMods("");','').replace('RefreshJoinPingAsync();','').replace('LoadChangelogAsync();','')
s=s.replace('LoadGitHubReleaseNotesAsync();','').replace('RefreshBackupsList();','')
s=s.replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','_dummy211').replace('Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)','_dummy211').replace('_dummy211','AppDomain.CurrentDomain.BaseDirectory')
(test/'Launcher.cs').write_text(s,encoding='utf-8-sig')
(test/'SocialHub.cs').write_text((src/'SocialHub.cs').read_text(encoding='utf-8-sig').replace('private void HandleClient','internal void HandleClient'),encoding='utf-8-sig')
(test/'Game211.cs').write_text((src/'Game211.cs').read_text(encoding="utf-8-sig").replace('Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)','AppDomain.CurrentDomain.BaseDirectory').replace('Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)','AppDomain.CurrentDomain.BaseDirectory').replace('Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)','AppDomain.CurrentDomain.BaseDirectory'),encoding="utf-8-sig")
c=(src/'Build.cmd').read_text().replace('set "SRC=%~dp0"','set "SRC='+str(src)+'\\"').replace('%~dp0..\\assets',str(root/'assets')).replace('%~dp0..\\ReVIved','%~dp0ReVIved').replace('"%SRC%Game211.cs"','"Game211.cs"').replace('/target:winexe','/target:exe /warn:0').replace('"%SRC%SocialHub.cs"','"SocialHub.cs"').replace('"%SRC%Launcher.cs"','"Launcher.cs"')
(test/'test.cmd').write_text(c)
subprocess.run(['cmd','/c','test.cmd'],cwd=test,check=True)
subprocess.run([test/'ReVIved-Radmin-Launcher.exe'],cwd=test,check=True,timeout=42)
