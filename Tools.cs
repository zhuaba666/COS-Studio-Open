using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dict=System.Collections.Generic.Dictionary<string,object>;
partial class Studio{
 static string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"COSStudio","Projects");
 string latest;
 static string Blender(){
 string candidate=File.Exists("blender-path.txt")?File.ReadAllText("blender-path.txt").Trim().Trim((char)34):Environment.GetEnvironmentVariable("COS_BLENDER");
 if(!string.IsNullOrWhiteSpace(candidate)&&File.Exists(candidate)&&Path.IsPathRooted(candidate)&&Path.GetFileName(candidate).Equals("blender.exe",StringComparison.OrdinalIgnoreCase))return candidate;
 var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles),"Blender Foundation");
 return Directory.Exists(dir)?Directory.GetDirectories(dir,"Blender *").OrderByDescending(s=>s).Select(d=>Path.Combine(d,"blender.exe")).FirstOrDefault(File.Exists):null;}
 static string Lookup(string q){
 if(!File.Exists("vectors.json"))return "缺少 vectors.json";var d=(Dict)Json().DeserializeObject(File.ReadAllText("vectors.json"));var idf=(Dict)d["idf"];var rows=(object[])d["rows"];var vectors=(object[])d["v"];
 var t=Regex.Matches(q.ToLowerInvariant(),@"[a-z0-9_]+|[一-鿿]").Cast<Match>().Select(m=>m.Value).ToArray();
 var words=t.Concat(t.Zip(t.Skip(1),(a,b)=>a+b)).Distinct().Where(idf.ContainsKey).ToDictionary(a=>a,a=>Convert.ToDouble(idf[a]));
 double norm=Math.Sqrt(words.Values.Sum(x=>x*x));if(norm==0)return "";
 var hits=new List<Tuple<double,string>>();
 for(int i=0;i<rows.Length;i++){double sum=0;
 foreach(object[] kv in (object[])vectors[i]){double val;if(words.TryGetValue((string)kv[0],out val))sum+=val*Convert.ToDouble(kv[1])/norm;}
 if(sum>0)hits.Add(Tuple.Create(sum,string.Join("  ",(object[])rows[i])));}
 return string.Join("\n\n",hits.OrderByDescending(h=>h.Item1).Take(5).Select(h=>h.Item1.ToString("0.000")+"  "+h.Item2+"  "+d["date"]));}
 string Diagnostics(){return "Blender   "+(Blender()??"未找到，可通过 COS_BLENDER 设置 blender.exe 完整路径")+"\n视频 Python   "+(Python()??"未找到")+"\nPhotoshop COM   "+(Type.GetTypeFromProgID("Photoshop.Application")==null?"未注册":"已注册")+"\n知识库   "+(Lookup("合成测试样例").Contains("合成测试样例")?"本地向量检索正常":"检查失败")+"\nNatron   "+(Natron()??"缺少 natron-path.txt，工程不放行")+"\n工程目录   "+root+"\n\n远程连接测试请使用模型设置中的测试按钮。";}
 static void Require(bool ok,string why){if(!ok)throw new InvalidDataException(why);}
 static Dict ParsePlan(string text){
 int a=text.IndexOf('{'),b=text.LastIndexOf('}');Require(a>=0&&b>a,"模型未返回 JSON。");
 return (Dict)Json().DeserializeObject(text.Substring(a,b-a+1));}
 static double Num(object v,double lo,double hi){Require(v is int||v is double||v is decimal,"缺少数值参数");double n=Convert.ToDouble(v);Require(!double.IsNaN(n)&&n>=lo&&n<=hi,"参数超出范围");return n;}
 static string ColorCode(object o){Require(o is string&&Regex.IsMatch((string)o,@"\A[0-9A-Fa-f]{6}\z"),"颜色格式错误");return (string)o;}
 static Dict Plan(Dict d,int w,int h,bool video=false){
 var p=new Dict{{"width",w},{"height",h}};
 Require(new[]{"office","gallery","studio"}.Contains((string)d["scene"]),"场景类型错误");p["scene"]=d["scene"];
 foreach(var k in new[]{"wall","floor","accent"})p[k]=ColorCode(d[k]);
 p["power"]=Num(d["power"],100,2200);p["camera"]=Num(d["camera"],.2,3);p["lens"]=Num(d["lens"],24,85);p["side"]=Num(d["side"],-1,1)<0?-1:1;
 p["contrast"]=(int)Num(d["contrast"],-25,25);p["brightness"]=(int)Num(d["brightness"],-30,30);
 var props=new List<object>();foreach(Dict o in (object[])d["props"]){
 var pos=(object[])o["pos"];var size=(object[])o["size"];
 Require(props.Count<64&&pos.Length==3&&size.Length==3&&new[]{"ball","box","column","chair","window","stairs","arch","shelf"}.Contains((string)o["kind"]),"物体参数错误");
 string finish=o.ContainsKey("finish")?(string)o["finish"]:"matte";
 Require(new[]{"metal","glass","glow","matte"}.Contains(finish),"材质错误");
 var rotation=o.ContainsKey("rotate")?(object[])o["rotate"]:new object[]{0,0,0};
 Require(rotation.Length==3,"角度错误");
 props.Add(new{foreground=o.ContainsKey("foreground")&&o["foreground"] is bool&&(bool)o["foreground"]&&Convert.ToDouble(pos[1])<0,finish=finish,rotate=rotation.Select(n=>Num(n,-360,360)).ToArray(),kind=o["kind"],color=ColorCode(o["color"]),pos=pos.Select(n=>Num(n,-8,8)).ToArray(),size=size.Select(n=>Num(n,.01,10)).ToArray()});}
 p["props"]=props;
 var regions=new List<object>();
 if(!video&&d.ContainsKey("regions"))foreach(Dict r in (object[])d["regions"]){
 var box=(object[])r["box"];Require(box.Length==4&&regions.Count<10,"精修区域过多");
 var q=box.Select(n=>Num(n,0,1)).ToArray();
 Require((q[2]-q[0]<1||q[3]-q[1]<1)&&q[2]-q[0]>=.03&&q[3]-q[1]>=.03,"精修框过小");
 regions.Add(new{box=q,light=(int)Num(r["light"],-15,15),detail=(int)Num(r["detail"],0,70)});}
 Require(video||regions.Count>=3,"模型须返回脸、发丝和接触区");p["regions"]=regions;return p;}
 static int[] Source(string src,string job){
 var img=new BitmapImage();img.BeginInit();img.CacheOption=BitmapCacheOption.OnLoad;img.UriSource=new Uri(src);img.EndInit();
 int w=img.PixelWidth,h=img.PixelHeight;Require(w>=64&&h>=64&&(long)w*h<=36000000,"原片须至少 64×64，最大 3600 万像素");
 var pixels=new FormatConvertedBitmap(img,PixelFormats.Bgra32,null,0);byte[] line=new byte[4*w];long alpha=0,opaque=0;
 for(int y=0;y<h;y++){pixels.CopyPixels(new Int32Rect(0,y,w,1),line,w*4,0);for(int x=3;x<line.Length;x+=4){if(line[x]<16)alpha++;if(line[x]>128)opaque++;}}
 Require(opaque>0,"原片全部透明");
 if(alpha>w*h*.01)File.WriteAllText(Path.Combine(job,"alpha.flag"),"supplied alpha");
 var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(pixels));using(var f=File.Create(Path.Combine(job,"source.png")))png.Save(f);return new[]{w,h};}
 static void PS(string job,string stage,int contrast,int brightness,string regions="[]"){
 dynamic app=Activator.CreateInstance(Type.GetTypeFromProgID("Photoshop.Application",true));
 string code=File.ReadAllText(Path.Combine(job,"compose.jsx"))+"("+Json().Serialize(job.Replace('\\','/'))+",\""+stage+"\","+contrast+","+brightness+","+regions+");";
 string reply=Convert.ToString(app.DoJavaScript(code));Require(reply=="OK","PS 执行失败");}
 static void Render(string job,string stage,CancellationToken token){
 var info=new ProcessStartInfo(Blender(),"--background --factory-startup --disable-autoexec --python-exit-code 7 --python scene.py -- "+stage){WorkingDirectory=job,UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true,RedirectStandardError=true};
 foreach(var k in new[]{"TEMP","TMP","BLENDER_USER_CONFIG","BLENDER_USER_SCRIPTS"})info.EnvironmentVariables[k]=Directory.CreateDirectory(Path.Combine(job,"tmp",k)).FullName;
 using(var proc=Process.Start(info)){var a=proc.StandardOutput.ReadToEndAsync();var b=proc.StandardError.ReadToEndAsync();
 using(token.Register(()=>{try{if(!proc.HasExited)proc.Kill();}catch{}}))proc.WaitForExit();
 File.WriteAllText(Path.Combine(job,stage+".log"),a.Result+b.Result);token.ThrowIfCancellationRequested();Require(proc.ExitCode==0,"Blender 失败，请查看 "+stage+".log");}}
 static void ValidateImage(string path,int[] dim,bool alpha){
 using(var fs=File.OpenRead(path)){
 var pic=BitmapFrame.Create(fs,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);Require(pic.PixelWidth==dim[0]&&pic.PixelHeight==dim[1],"输出尺寸错误");
 if(alpha){var b=new FormatConvertedBitmap(pic,PixelFormats.Bgra32,null,0);byte[] line=new byte[dim[0]*4];bool clear=false,solid=false;
 for(int y=0;y<dim[1]&&!(clear&&solid);y++){b.CopyPixels(new Int32Rect(0,y,dim[0],1),line,line.Length,0);for(int i=3;i<line.Length;i+=4){clear|=line[i]<30;solid|=line[i]>128;}}
 Require(clear&&solid,"请提供已抠好主体的透明 PNG，PS 未能提取有效主体。");}}}
}