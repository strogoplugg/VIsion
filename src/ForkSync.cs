using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Controls;
using System.Globalization;
using Map=System.Collections.Generic.Dictionary<string,string>;
using Obj=System.Collections.Generic.Dictionary<string,object>;

namespace ReVIvedRadmin {
 public partial class MainWindow {
  sealed class ForkProfile {
   internal string Kind, Root, Data, Json, Native, Toml, Error;
   internal Obj Doc = new Obj();
   internal Map Launch=new Map(StringComparer.OrdinalIgnoreCase), NativeValues=new Map(StringComparer.OrdinalIgnoreCase);
   internal List<string> Files=new List<string>();
   internal string Source {get{return Kind+" · "+(Error??(Files.Count==0?L.T("feature211_0"):String.Join(" + ",Files)));}}
   internal Map Values(){
    var values=new Map(Launch,StringComparer.OrdinalIgnoreCase);
    foreach(var item in NativeValues)if(item.Value!="default"||!values.ContainsKey(item.Key))values[item.Key]=item.Value;
    return values;
   }
   internal string Stamp(){return Kind+"|"+Root+"|"+Data+"|"+Error+"|"+String.Join("|",Files.Select(x=>x+":"+File.GetLastWriteTimeUtc(x).Ticks));}
  }
  static string KindFor(string exe){
   string name=Path.GetFileName(exe??"").ToLowerInvariant();
   if(name.Contains("friendzone"))return "Friendzone";
   if(name.Contains("pengvin"))return "PengVIn";
   if(name.Contains("bogdy")||name.StartsWith("victory"))return "VIctory Bogdy";
   if(name.Contains("vodka"))return "VODKA";
   if(name=="larp.exe")return "Larpcity";
   string path=(exe??"").ToLowerInvariant();
   return path.Contains("friendzone")?"Friendzone":path.Contains("pengvin")?"PengVIn":path.Contains("bogdy")?"VIctory Bogdy":path.Contains("vodka")?"VODKA":"Larpcity";
  }
  static string FirstFile(params string[] paths){return paths.FirstOrDefault(x=>!String.IsNullOrWhiteSpace(x)&&File.Exists(x))??"";}
  static string Child(string dir,string rel){return String.IsNullOrWhiteSpace(dir)?"":Path.Combine(dir,rel);}
  static string NativeFile(string dir){return Child(dir,@"7952987A\settings.ini");}
  static string ConfigPath(Obj doc,string root,params string[] names){
   object section;var paths=doc.TryGetValue("paths",out section)&&section is Obj?(Obj)section:doc;
   foreach(string name in names){
    object raw;if(!paths.TryGetValue(name,out raw)||!(raw is string)||String.IsNullOrWhiteSpace((string)raw))continue;
    string file=Environment.ExpandEnvironmentVariables(((string)raw).Trim());
    if(!Path.IsPathRooted(file))file=Child(root,file);
    if(!String.IsNullOrEmpty(file))return Path.GetFullPath(file).TrimEnd('\\');
   }
   return "";
  }
  static void CollectFlags(Obj doc,Map map,bool nested,string prefix=""){
   foreach(var kv in doc){
    string key=KeyName(kv.Key);
    if(Regex.IsMatch(key,"password|token|secret|credential|api_key|auth_|private_key"))continue;
    if(kv.Value is Obj){
     if(key=="paths"||key=="profiles")continue;
     if(nested||Regex.IsMatch(key,"^(launch|graphics|display|video|render|dlss|theme|colors|colour|settings|hdr)$"))
      CollectFlags((Obj)kv.Value,map,true,prefix+(Regex.IsMatch(key,"^(theme|colors|dlss|hdr)$")?key+"_":""));
    }else if(kv.Value!=null&&!(kv.Value is Array)){
     if(nested||Regex.IsMatch(key,"^(console|resolution|skip_|rt|ray_|ultrawide|vsync|tearing|allow_tearing|own_picture|texture|quality|frame|reflex|hdr|color|colour|gamma|brightness|contrast|saturation|dlss|fsr|render|upscaler|gpu|vram|stream_budget|kept_mips|inflate_cache|vehicle_|clean_local|theme)"))
      map[prefix+key]=Convert.ToString(kv.Value,CultureInfo.InvariantCulture);
    }
   }
  }
  static Map ParseGraphics(string path){
   var result=new Map(StringComparer.OrdinalIgnoreCase);
   foreach(string raw in File.ReadLines(path)){
    var match=Regex.Match(raw,@"^\s*([\w.-]+)\s*=\s*(.*)$");if(!match.Success)continue;
    string key=KeyName(match.Groups[1].Value.Split('.').Last());
    if(Regex.IsMatch(key,"password|token|secret|credential|api_key|auth_|private_key"))continue;
    string value=match.Groups[2].Value.Trim();
    if(value.StartsWith("\"")||value.StartsWith("'")){
     int end=value.IndexOf(value[0],1);if(end>0)value=value.Substring(1,end-1);
    }else value=Regex.Replace(value,@"\s*;.*$|\s+#.*$","").Trim();
    result[key]=value;
   }
   return result;
  }
  ForkProfile ProfileFor(string explicitFriendzone=null){
   string exe=explicitFriendzone??FindForkExe(_cfg.VodkaDir);
   string root=String.IsNullOrEmpty(exe)?_cfg.VodkaDir??"":Path.GetDirectoryName(exe);
   string kind=explicitFriendzone!=null?"Friendzone":KindFor(String.IsNullOrEmpty(exe)?root:exe);
   var p=new ForkProfile{Kind=kind,Root=root,Data=Local(@"larp\data"),Native="",Json="",Toml=""};
   try{
    string home=kind=="VODKA"?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),"app.skuza.vodka"):
     kind=="Friendzone"?Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),"Friendzone-Vodka-working"):
     Local(kind=="VIctory Bogdy"?"VIctoryBogdy":kind=="PengVIn"?"PengVIn":"larp");
    string standard=Path.Combine(home,kind=="VODKA"?"launcher-config.json":kind=="VIctory Bogdy"?@"launcher\config.json":"config.json");
    p.Json=FirstFile(standard,Child(root,"launcher-config.json"),Child(root,@"launcher\config.json"),Child(root,"config.json"),Child(home,"launcher-config.json"));
    if(p.Json!=""){
     p.Files.Add(p.Json);p.Doc=new JavaScriptSerializer().Deserialize<Obj>(File.ReadAllText(p.Json))??new Obj();
     CollectFlags(p.Doc,p.Launch,false);
    }
    p.Toml=FirstFile(Child(root,"config.toml"),Child(home,"config.toml"));
    if(p.Toml!=""){
     p.Files.Add(p.Toml);foreach(var item in ParseGraphics(p.Toml))p.Launch[item.Key]=item.Value;
    }
    string custom=ConfigPath(p.Doc,root,"dataDir","data_dir");
    if(custom!=""&&custom.Length<4)throw new InvalidDataException(custom);
    var dirs=new List<string>();
    if(custom!="")dirs.Add(custom);
    if(kind=="Larpcity"&&Path.IsPathRooted(_cfg.AppDataDir??"")&&String.Equals(Path.GetFileName(_cfg.AppDataDir.TrimEnd('\\')),"larp",StringComparison.OrdinalIgnoreCase))dirs.Add(Path.Combine(_cfg.AppDataDir,"data"));
    if(kind=="Friendzone"||kind=="PengVIn")dirs.Add(Child(root,"data"));
    dirs.Add(Path.Combine(home,"data"));dirs.Add(Child(root,"data"));
    if(kind=="VIctory Bogdy"||kind=="Larpcity"||kind=="PengVIn")dirs.Add(Local(@"larp\data"));
    p.Data=custom!=""?custom:dirs.FirstOrDefault(d=>File.Exists(NativeFile(d)))??dirs.FirstOrDefault(Directory.Exists)??Path.Combine(home,"data");
    p.Native=FirstFile(NativeFile(p.Data),Child(root,"settings.ini"),Child(home,"settings.ini"),Child(p.Data,"settings.ini"));
    if(p.Native!=""){p.Files.Add(p.Native);p.NativeValues=ParseGraphics(p.Native);}
   }catch(Exception ex){p.Error=ex.Message;}
   return p;
  }
  TextBlock gameProfile,hostProfile,splitProfile,splitDetails;
  static string Summary(ForkProfile p){
   var data=p.Values();
   string[] keys={"upscaler","upscaler_mode","frame_generator","frame_generation","frame_rate","rt","hdr","color_filter","gamma","theme_preset"};
   string[] labels={"","", "FG ","","FPS ","RT ","HDR ",L.T("sync_color")+" ","γ ",L.T("sync_theme")+" "};
   var parts=new List<string>{p.Kind};
   for(int i=0;i<keys.Length;i++){
    string v=ForkFiles.Get(data,keys[i]);
    if(!String.IsNullOrWhiteSpace(v)&&v!="default")parts.Add(labels[i]+(v=="dlss"?"DLSS":v));
   }
   return p.Error!=null||p.Files.Count==0?p.Source:String.Join("  ·  ",parts);
  }
  static void ShowProfile(TextBlock block,ForkProfile p){
   if(block==null)return;block.Text=Summary(p);block.ToolTip=p.Source;
  }
  void SyncFriendzone(string exe){
   if(splitProfile==null)return;
   var p=ProfileFor(exe??"");ShowProfile(splitProfile,p);if(splitDetails!=null)splitDetails.Text=p.Source+"\n"+Describe(p);
  }
  static void CopyGraphics(ForkProfile p,string data){
   if(String.IsNullOrEmpty(p.Native)||String.IsNullOrEmpty(data))return;
   string file=NativeFile(data);
   if(String.Equals(Path.GetFullPath(file),Path.GetFullPath(p.Native),StringComparison.OrdinalIgnoreCase))return;
   if(String.Equals(data,p.Data,StringComparison.OrdinalIgnoreCase))return;
   Directory.CreateDirectory(Path.GetDirectoryName(file));
   if(File.Exists(file)&&File.ReadAllBytes(file).SequenceEqual(File.ReadAllBytes(p.Native)))return;
   string tmp=file+"."+Guid.NewGuid().ToString("N");
   File.Copy(p.Native,tmp);
   if(File.Exists(file))File.Replace(tmp,file,File.Exists(file+".before-sync")?null:file+".before-sync");
   else File.Move(tmp,file);
  }
  static void ConfigureProfile(ProcessStartInfo psi,ForkProfile p,string data){
   if(p.Error!=null)throw new InvalidDataException(p.Error);
   CopyGraphics(p,data);
   var env=psi.EnvironmentVariables;env["LARP_DATA_DIR"]=data;
   foreach(string folder in new[]{"dlss","fsr","xess","streamline","shader-replace"}){
    string path=Child(p.Root,folder);
    if(Directory.Exists(path))env["LARP_"+(folder=="shader-replace"?"SHADER_REPLACE":folder.ToUpperInvariant()+"_PATH")]=path;
   }
   foreach(string pair in new[]{"bindings:BINDINGS","cacheDir:CACHE_DIR","shaderReplace:SHADER_REPLACE","modsDir:MODS_DIR"}){
    var a=pair.Split(':');string file=ConfigPath(p.Doc,p.Root,a[0],KeyName(a[0]));
    if(file!="")env["LARP_"+a[1]]=file;
   }
   // Only explicit launcher flags belong in the environment. Native INI values retain units and spelling.
   foreach(string key in "resolution rt ultrawide dlss_preset dlss_int8 vsync tearing frame_rate frame_generator frame_generation reflex upscaler upscaler_mode hdr gamma color_filter ray_reconstruction async_compute rain_fix weather_fix subrender_workers lazy_pipelines perf_overlay hide_pipeline_banner ds_triggers ds_trigger_strength ds_lightbar ds_haptics no_letterbox mip_bias".Split(' ')){
    string v=ForkFiles.Get(p.Launch,key);
    if(String.IsNullOrWhiteSpace(v)||v=="default"||v=="auto"||p.NativeValues.ContainsKey(key)&&p.NativeValues[key]!="default")continue;
    string low=v.ToLowerInvariant();
    if(key=="dlss_int8"||low=="true"||low=="false")v=On(low)?"1":"0";
    env["LARP_"+(key=="tearing"?"ALLOW_TEARING":key.ToUpperInvariant())]=v;
   }
   if(On(ForkFiles.Get(p.Launch,"hdr_on")))env["LARP_HDR"]="on";
   if(On(ForkFiles.Get(p.Launch,"hdr_off")))env["LARP_HDR"]="off";
   if(On(ForkFiles.Get(p.Launch,"gpu_crash_diagnostics")))env["LARP_D3D12_DRED"]="hw";
   string lang=ForkFiles.Get(p.Launch,"game_language");if(lang!=""&&lang!="auto")env["LARP_GAME_LANGUAGE"]=lang;
   if(On(ForkFiles.Get(p.Launch,"use_mfg_unlocker"))){
    string mfg=ForkFiles.Get(p.Launch,"mfg_unlocker");if(mfg=="")mfg=Child(p.Root,@"mfg\MFGUnlocker.dll");
    if(File.Exists(mfg))env["LARP_MFG_UNLOCKER"]=mfg;
   }
  }
  ForkProfile ApplyVideo(ProcessStartInfo psi,string splitData=null){
   var p=ProfileFor();
   if(reloadVideo!=null)reloadVideo();
   string dir=splitData??(_cfg.SaveSlot==0?p.Data:SaveDir());
   ConfigureProfile(psi,p,dir);
   string bindings=BindingPath();if(File.Exists(bindings))psi.EnvironmentVariables["LARP_BINDINGS"]=bindings;
   var values=p.Values();
   if(!values.ContainsKey("frame_rate"))psi.EnvironmentVariables["LARP_FRAME_RATE"]=Convert.ToString(_joinFps.SelectedItem??_cfg.FrameRate);
   if(!values.ContainsKey("ultrawide"))psi.EnvironmentVariables["LARP_ULTRAWIDE"]=_joinUltrawide.IsChecked==true?"1":"0";
   return p;
  }
  static string ConsoleFor(Map values,string fallback){
   string v=ForkFiles.Get(values,"console",fallback);
   return v=="series-x"||v=="series-s"||v=="ps5-pro"?v:fallback;
  }
 }
}
