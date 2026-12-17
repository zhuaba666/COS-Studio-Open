using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Dict=System.Collections.Generic.Dictionary<string,object>;
partial class Studio{
 static string Python(){
 string path=File.Exists("python-path.txt")?File.ReadAllText("python-path.txt").Trim().Trim('"'):null;
 if(path!=null&&Path.IsPathRooted(path)&&File.Exists(path)&&Path.GetFileName(path).Equals("python.exe",StringComparison.OrdinalIgnoreCase))return path;
 return (Environment.GetEnvironmentVariable("PATH")??"").Split(';').Where(d=>Path.IsPathRooted(d)).Select(d=>Path.Combine(d,"python.exe")).FirstOrDefault(File.Exists);}
 static bool Aligned(Dict review){
 var frames=(object[])review["frames"];if(frames.Length!=3)return false;
 foreach(Dict f in frames){
 if(!object.Equals(f["plastic"],false)||!object.Equals(f["cameraMismatch"],false)||!(f["evidence"] is string)||((string)f["evidence"]).Trim().Length<8)return false;
 foreach(string k in new[]{"composition","material","lighting"})if(Num(f[k],0,10)<9)return false;}
 return true;}
 static Dict ScenePlan(Dict raw,int w,int h){
 raw["brightness"]=0;raw["contrast"]=0;raw["lens"]=36;
 var result=Plan(raw,w,h,true);result.Remove("regions");
 result["scale"]=Num(raw["scale"],.01,50);result["lensFactor"]=Num(raw["lensFactor"],.85,1.15);
 return result;}
 static readonly string[] VideoAssets=new[]{
  "Camera.blend","track.json","Master.json","motion.py","cycles_policy.py","scene.py","structures.py",
  "ref0.png","ref1.png","ref2.png","test0.png","test1.png","test2.png"
 };
 static string VideoDigest(string dir){
  using(var sha=SHA256.Create()){
   var bytes=new byte[65536];
   foreach(string name in VideoAssets){
    using(var file=File.OpenRead(Path.Combine(dir,name))){
     int n;while((n=file.Read(bytes,0,bytes.Length))>0)sha.TransformBlock(bytes,0,n,bytes,0);
    }
   }
   sha.TransformFinalBlock(new byte[0],0,0);
   return BitConverter.ToString(sha.Hash).Replace("-","").ToLowerInvariant();
  }
 }
 sealed class VideoCandidate{
  public readonly string Dir,Digest;
  public VideoCandidate(string dir){
   Dir=dir;Digest=File.ReadAllText(Path.Combine(dir,"digest.txt")).Trim();
   Check();
  }
  public void Check(){
   Require(Digest==VideoDigest(Dir),"试帧或工程文件已变更，请重新生成并审核");
   Require(!File.Exists(Path.Combine(Dir,"approval.json")),"该候选已审批，请重新生成后再审核");
  }
 }
 static string NewVideoProject(string workspace,string prefix){
  return Directory.CreateDirectory(Path.Combine(workspace,prefix+Guid.NewGuid().ToString("N"))).FullName;
 }
 static async Task<bool> RenderReviewedVideo(VideoCandidate[] ready,Func<VideoCandidate[],bool> confirm,Func<VideoCandidate,Task> launch,CancellationToken token){
  Require(ready.Length>0,"没有可审核镜头");
  token.ThrowIfCancellationRequested();
  foreach(var candidate in ready)candidate.Check();
  if(!confirm(ready))return false;
  token.ThrowIfCancellationRequested();
  foreach(var candidate in ready)candidate.Check();
  foreach(var candidate in ready){token.ThrowIfCancellationRequested();candidate.Check();await launch(candidate);}
  return true;
 }
 static void WriteVideoApproval(VideoCandidate candidate){
  candidate.Check();
  using(var f=new FileStream(Path.Combine(candidate.Dir,"approval.json"),FileMode.CreateNew))
  using(var w=new StreamWriter(f))
   w.Write(Json().Serialize(new{aligned=true,humanReviewed=true,digest=candidate.Digest}));
 }
 static Image ReviewImage(string path){
  var bitmap=new BitmapImage();
  using(var file=File.OpenRead(path)){
   bitmap.BeginInit();bitmap.CacheOption=BitmapCacheOption.OnLoad;bitmap.StreamSource=file;bitmap.EndInit();
  }
  bitmap.Freeze();
  return new Image{Source=bitmap,Stretch=Stretch.Uniform,MaxHeight=340,Margin=new Thickness(4)};
 }
 bool ReviewVideo(VideoCandidate[] ready){
  var win=new Window{Title="人工审核 · 原片与 Cycles 试帧",Owner=w,Width=1080,
    Height=Math.Min(900,SystemParameters.WorkArea.Height*.92),WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var dock=new DockPanel{Margin=new Thickness(12)};win.Content=dock;
  var bottom=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
  DockPanel.SetDock(bottom,Dock.Bottom);dock.Children.Add(bottom);
  var cancel=new Button{Content="不通过，保留试帧",IsCancel=true,Padding=new Thickness(12,8,12,8),Margin=new Thickness(4)};
  var accept=new Button{Content="确认并渲染全序列",IsEnabled=false,Padding=new Thickness(12,8,12,8),Margin=new Thickness(4)};
  accept.Click+=(sender,args)=>win.DialogResult=true;
  bottom.Children.Add(cancel);bottom.Children.Add(accept);
  var list=new StackPanel();
  dock.Children.Add(new ScrollViewer{Content=list,VerticalScrollBarVisibility=ScrollBarVisibility.Auto});
  list.Children.Add(new TextBlock{Text="每个镜头检查首、中、尾：左侧原片，右侧 Cycles 试帧。只认可画面本身，不以模型评分代替人工审核。",TextWrapping=TextWrapping.Wrap,Margin=new Thickness(4)});
  var checks=new System.Collections.Generic.List<CheckBox>();
  for(int i=0;i<ready.Length;i++){
   var candidate=ready[i];
   list.Children.Add(new TextBlock{Text="镜头 "+(i+1)+" · "+Path.GetFileName(candidate.Dir),FontWeight=FontWeights.Bold,Margin=new Thickness(4,12,4,4)});
   for(int frame=0;frame<3;frame++){
    list.Children.Add(new TextBlock{Text=new[]{"首帧","中帧","尾帧"}[frame],Margin=new Thickness(4)});
    var compare=new System.Windows.Controls.Primitives.UniformGrid{Columns=2};
    compare.Children.Add(ReviewImage(Path.Combine(candidate.Dir,"ref"+frame+".png")));
    compare.Children.Add(ReviewImage(Path.Combine(candidate.Dir,"test"+frame+".png")));
    list.Children.Add(compare);
   }
   var check=new CheckBox{Content="该镜头三组构图、材质、光影和机位已核对",Margin=new Thickness(4,6,4,12)};
   checks.Add(check);
   check.Checked+=(sender,args)=>accept.IsEnabled=checks.All(c=>c.IsChecked==true);
   check.Unchecked+=(sender,args)=>accept.IsEnabled=false;
   list.Children.Add(check);
  }
  return win.ShowDialog()==true;
 }
 async Task<VideoCandidate> Shot(string job,string input,int budget,CancellationToken token){
 var info=ParsePlan(File.ReadAllText(Path.Combine(job,"track.json")));
 int width=(int)info["testW"],height=(int)info["testH"];
 string schema=Schema.Split(new[]{"返回所有字段"},StringSplitOptions.None)[0]+
 "仅重建三维环境。额外必填 scale（相对轨迹到场景米数，0.01-50），lensFactor（焦距修正系数0.85-1.15）。不需要人物参数。首帧相机固定在(0,-5,camera)朝向(0,0,1.16)，焦距反推值："+info["lens"]+" mm。任务："+input;
 var refs=Enumerable.Range(0,3).Select(i=>Path.Combine(job,"ref"+i+".png")).ToArray();
 var raw=ParsePlan(await Ask(api,schema,refs,token));
 var seen=new System.Collections.Generic.HashSet<string>();
 for(int i=1;i<=budget;i++){
 token.ThrowIfCancellationRequested();
 string spec=Json().Serialize(ScenePlan(raw,width,height));
 Require(seen.Add(spec),"镜头修正方案重复，未放行");
 string dir=Directory.CreateDirectory(Path.Combine(job,"Try"+i.ToString("00"))).FullName;
 foreach(string n in new[]{"scene.py","structures.py","cycles_policy.py","motion.py"})File.Copy(n,Path.Combine(dir,n));
 foreach(string n in refs.Concat(new[]{Path.Combine(job,"track.json")}))File.Copy(n,Path.Combine(dir,Path.GetFileName(n)));
 File.WriteAllText(Path.Combine(dir,"Master.json"),spec);
 Step(job,Path.GetFileName(job)+" · 第 "+i+" 轮 · Cycles 三帧测试");
 await Task.Run(()=>Render(dir,"Master",token));token.ThrowIfCancellationRequested();
 var views=Enumerable.Range(0,3).Select(j=>Path.Combine(dir,"test"+j+".png")).ToArray();
 var pairs=refs.Concat(views).Select((n,j)=>{ValidateImage(n,new[]{width,height},false);string path=Path.Combine(dir,"view"+j+".jpg");Jpeg(n,path,null,Math.Max(width,height));return path;}).ToArray();
 var review=ParsePlan(await Ask(api,"前3张是原片首中尾，后3张是对应的 Cycles 测试帧。逐对比对并只返回 JSON，frames 为三个对象，字段 composition、material、lighting 均0到10分，plastic、cameraMismatch 为布尔值，evidence 为具体可见依据。无法判断须标为不通过。任一分数低于9或出现塑料感、机位偏差时，顶层 next 给出完整修正场景。旧参数："+spec+"\n"+schema,pairs,token));
 File.WriteAllText(Path.Combine(dir,"review.json"),Json().Serialize(review));
 if(Aligned(review))return new VideoCandidate(dir);
 Require(review.ContainsKey("next")&&review["next"] is Dict,"三帧未对齐，模型未给出修正");raw=(Dict)review["next"];}
 throw new InvalidDataException("测试轮次用尽，未渲染序列");}
 static void VideoGateSelfTest(){
  string temp=NewVideoProject(Path.GetTempPath(),"COSStudio-video-gate-test-");
  try{
   Func<string,VideoCandidate> make=name=>{
    string dir=Directory.CreateDirectory(Path.Combine(temp,name)).FullName;
    foreach(string asset in VideoAssets)File.WriteAllText(Path.Combine(dir,asset),asset);
    File.WriteAllText(Path.Combine(dir,"digest.txt"),VideoDigest(dir));
    return new VideoCandidate(dir);
   };
   var pass=new Dict{{"frames",Enumerable.Range(0,3).Select(i=>(object)new Dict{
    {"plastic",false},{"cameraMismatch",false},{"evidence","Synthetic alignment report"},
    {"composition",9},{"material",9},{"lighting",9}
   }).ToArray()}};
   Require(Aligned(pass),"synthetic model pass");
   var a=make("A");var b=make("B");int launches=0;
   Func<VideoCandidate,Task> launch=c=>{launches++;WriteVideoApproval(c);return Task.FromResult(0);};
   Require(!RenderReviewedVideo(new[]{a,b},xs=>false,launch,CancellationToken.None).GetAwaiter().GetResult(),"declined");
   Require(launches==0&&!File.Exists(Path.Combine(a.Dir,"approval.json"))&&!File.Exists(Path.Combine(b.Dir,"approval.json")),"declined gate");
   bool stale=false;
   try{RenderReviewedVideo(new[]{a,b},xs=>{File.AppendAllText(Path.Combine(b.Dir,"test2.png"),"change");return true;},launch,CancellationToken.None).GetAwaiter().GetResult();}
   catch(InvalidDataException){stale=true;}
   Require(stale&&launches==0&&!File.Exists(Path.Combine(a.Dir,"approval.json"))&&!File.Exists(Path.Combine(b.Dir,"approval.json")),"stale gate");
   var c2=make("C");var d=make("D");bool cancelled=false;
   using(var token=new CancellationTokenSource()){
    try{RenderReviewedVideo(new[]{c2,d},xs=>{token.Cancel();return true;},launch,token.Token).GetAwaiter().GetResult();}
    catch(OperationCanceledException){cancelled=true;}
   }
   Require(cancelled&&launches==0&&!File.Exists(Path.Combine(c2.Dir,"approval.json")),"cancelled gate");
   Require(RenderReviewedVideo(new[]{c2,d},xs=>true,launch,CancellationToken.None).GetAwaiter().GetResult()&&launches==2,"approved gate");
   foreach(var candidate in new[]{c2,d}){
    var approval=Json().Deserialize<Dict>(File.ReadAllText(Path.Combine(candidate.Dir,"approval.json")));
    Require(object.Equals(approval["humanReviewed"],true)&&object.Equals(approval["digest"],candidate.Digest),"approval recorded");
   }
  }finally{
   if(Path.GetFullPath(Path.GetDirectoryName(temp)).TrimEnd(Path.DirectorySeparatorChar)==Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar)&&Path.GetFileName(temp).StartsWith("COSStudio-video-gate-test-",StringComparison.Ordinal))Directory.Delete(temp,true);
  }
 }
 async void Video(){
 if(pending!=null)return;
 if(api.model==""){Settings();return;}
 if(Python()==null||Blender()==null){MessageBox.Show("请检查 Blender 和 Python（需 OpenCV、NumPy、SciPy）。");return;}
 var pick=new Microsoft.Win32.OpenFileDialog{Filter="参考视频|*.mp4;*.mov;*.mkv;*.avi"};
 if(pick.ShowDialog()!=true)return;
 string input=task.Text.Trim();int budget=Rounds();
 Busy(true);pending=new CancellationTokenSource();var token=pending.Token;Output();log.Clear();
 try{
 latest=NewVideoProject(root,"Video-");
 Step(latest,"本地提取关键帧与解算相机 · "+latest);
 File.Copy("track.py",Path.Combine(latest,"track.py"));
 await Task.Run(()=>RunCheck(latest,Python(),"-B track.py \""+pick.FileName+"\"","solve",token));
 var shots=Json().Deserialize<string[]>(File.ReadAllText(Path.Combine(latest,"shots.json")));
 if(MessageBox.Show("已解算 "+shots.Length+" 个镜头。将向 "+Endpoint(api)+" 发送文字任务和每镜头首、中、尾及对应测试图，最多 "+((budget+1)*shots.Length)+" 次计费请求。模型通过后只显示试帧；人工确认后才在本机渲染三维环境 PNG 序列。","视频 · "+api.model,MessageBoxButton.OKCancel)!=MessageBoxResult.OK){status.Text="仅完成解算";return;}
 var ready=new System.Collections.Generic.List<VideoCandidate>();
 foreach(var shot in shots)ready.Add(await Shot(Path.Combine(latest,shot),input,budget,token));
 bool rendered=await RenderReviewedVideo(ready.ToArray(),ReviewVideo,async candidate=>{
 var dir=candidate.Dir;
 WriteVideoApproval(candidate);
 token.ThrowIfCancellationRequested();Step(latest,"正在渲染序列 "+dir);
 await Task.Run(()=>RunCheck(dir,Blender(),"--background --factory-startup --disable-autoexec Camera.blend --python-exit-code 7 --python motion.py","sequence",token));
 var track=ParsePlan(File.ReadAllText(Path.Combine(dir,"track.json")));
 int count=((object[])track["poses"]).Length;
 for(int n=1;n<=count;n++){token.ThrowIfCancellationRequested();ValidateImage(Path.Combine(dir,"frames",n.ToString("D6")+".png"),new[]{(int)track["width"],(int)track["height"]},false);}
 },token);
 Step(latest,rendered?"序列已验证，待成片验收":"未完成人工确认，只保留试帧");}
 catch(Exception e){status.Text=token.IsCancellationRequested?"已取消":"镜头任务中断";log.AppendText((e is InvalidDataException?e.Message:e.GetType().Name)+" · 查看 solve.log 和各轮日志");}
 finally{pending.Dispose();pending=null;Busy(false);}}
}