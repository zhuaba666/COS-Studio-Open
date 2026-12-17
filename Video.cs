using System;
using System.IO;
using System.Linq;
using System.Windows;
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
 async Task<string> Shot(string job,string input,int budget,CancellationToken token){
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
 if(Aligned(review)){
 File.WriteAllText(Path.Combine(dir,"approval.json"),Json().Serialize(new{aligned=true,digest=File.ReadAllText(Path.Combine(dir,"digest.txt")).Trim()}));
 return dir;}
 Require(review.ContainsKey("next")&&review["next"] is Dict,"三帧未对齐，模型未给出修正");raw=(Dict)review["next"];}
 throw new InvalidDataException("测试轮次用尽，未渲染序列");}
 async void Video(){
 if(pending!=null)return;
 if(api.model==""){Settings();return;}
 if(Python()==null||Blender()==null||Path.GetPathRoot(root).StartsWith("C:",StringComparison.OrdinalIgnoreCase)){MessageBox.Show("请检查非 C 盘工程目录、Blender 和 Python（需 OpenCV、NumPy、SciPy）。");return;}
 var pick=new Microsoft.Win32.OpenFileDialog{Filter="参考视频|*.mp4;*.mov;*.mkv;*.avi"};
 if(pick.ShowDialog()!=true)return;
 string input=task.Text.Trim();int budget=Rounds();
 Busy(true);pending=new CancellationTokenSource();var token=pending.Token;Output();log.Clear();
 try{
 latest=Directory.CreateDirectory(Path.Combine(root,"Video-"+Guid.NewGuid().ToString("N"))).FullName;
 Step(latest,"本地提取关键帧与解算相机 · "+latest);
 File.Copy("track.py",Path.Combine(latest,"track.py"));
 await Task.Run(()=>RunCheck(latest,Python(),"-B track.py \""+pick.FileName+"\"","solve",token));
 var shots=Json().Deserialize<string[]>(File.ReadAllText(Path.Combine(latest,"shots.json")));
 if(MessageBox.Show("已解算 "+shots.Length+" 个镜头。将向 "+Endpoint(api)+" 发送文字任务和每镜头首、中、尾及对应测试图，最多 "+((budget+1)*shots.Length)+" 次计费请求。所有镜头通过后自动在本机渲染三维环境 PNG 序列。","视频 · "+api.model,MessageBoxButton.OKCancel)!=MessageBoxResult.OK){status.Text="仅完成解算";return;}
 var ready=new System.Collections.Generic.List<string>();
 foreach(var shot in shots)ready.Add(await Shot(Path.Combine(latest,shot),input,budget,token));
 foreach(var dir in ready){
 token.ThrowIfCancellationRequested();Step(latest,"正在渲染序列 "+dir);
 await Task.Run(()=>RunCheck(dir,Blender(),"--background --factory-startup --disable-autoexec Camera.blend --python-exit-code 7 --python motion.py","sequence",token));
 var track=ParsePlan(File.ReadAllText(Path.Combine(dir,"track.json")));
 int count=((object[])track["poses"]).Length;
 for(int n=1;n<=count;n++){token.ThrowIfCancellationRequested();ValidateImage(Path.Combine(dir,"frames",n.ToString("D6")+".png"),new[]{(int)track["width"],(int)track["height"]},false);}}
 Step(latest,"序列已验证，待视觉验收");}
 catch(Exception e){status.Text=token.IsCancellationRequested?"已取消":"镜头任务中断";log.AppendText((e is InvalidDataException?e.Message:e.GetType().Name)+" · 查看 solve.log 和各轮日志");}
 finally{pending.Dispose();pending=null;Busy(false);}}
}