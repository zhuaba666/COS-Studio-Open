using System;
using System.IO;
using System.Linq;
using System.IO.Compression;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Dict=System.Collections.Generic.Dictionary<string,object>;
partial class Studio{
 string baseline,baselineHash;
 static string Hash(Stream f){using(var h=SHA256.Create())return BitConverter.ToString(h.ComputeHash(f)).Replace("-","").ToLowerInvariant();}
 static string HashFile(string n){using(var f=File.OpenRead(n))return Hash(f);}
 void ChooseBaseline(){
 if(baseline!=null){baseline=null;baselineHash=null;B("Baseline").Content="  选择参考图";return;}
 var d=new Microsoft.Win32.OpenFileDialog{Filter="PNG 参考图|*.png"};
 if(d.ShowDialog()!=true)return;
 try{baselineHash=HashFile(d.FileName);}catch(IOException){MessageBox.Show("无法读取参考图。");return;}catch(UnauthorizedAccessException){MessageBox.Show("没有参考图的读取权限。");return;}
 baseline=d.FileName;B("Baseline").Content="  参考图已锁定 · 移除";}
 static string Natron(){
 string path=File.Exists("natron-path.txt")?File.ReadAllText("natron-path.txt").Trim().Trim('"'):Environment.GetEnvironmentVariable("COS_NATRON");
 if(!string.IsNullOrEmpty(path)&&Path.IsPathRooted(path)&&File.Exists(path)&&Path.GetFileName(path).Equals("NatronRenderer.exe",StringComparison.OrdinalIgnoreCase))return path;
 return new[]{@"C:\Program Files\Natron\bin\NatronRenderer.exe",@"C:\Program Files\INRIA\Natron\bin\NatronRenderer.exe"}.FirstOrDefault(File.Exists);}
 static int Rounds(){int r;return File.Exists("rounds.txt")&&int.TryParse(File.ReadAllText("rounds.txt"),out r)&&r>=2&&r<=12?r:5;}
 static void Jpeg(string path,string dest,double[] area,int size){
 using(var stream=File.OpenRead(path)){
 BitmapSource img=BitmapFrame.Create(stream,BitmapCreateOptions.None,BitmapCacheOption.OnLoad);
 if(area!=null){int w=img.PixelWidth,h=img.PixelHeight;int x=(int)(w*area[0]),y=(int)(h*area[1]);
 img=new CroppedBitmap(img,new Int32Rect(x,y,Math.Max(1,(int)(w*area[2])-x),Math.Max(1,(int)(h*area[3])-y)));}
 double k=Math.Min(1,(double)size/Math.Max(img.PixelWidth,img.PixelHeight));if(k<1)img=new TransformedBitmap(img,new ScaleTransform(k,k));
 var enc=new JpegBitmapEncoder{QualityLevel=91};enc.Frames.Add(BitmapFrame.Create(new FormatConvertedBitmap(img,PixelFormats.Bgr24,null,0)));
 using(var f=File.Create(dest))enc.Save(f);}}
 static string[] Views(string dir,Dict plan){
 var views=new List<string>{Path.Combine(dir,"Master.jpg")};
 var boxes=(object[])Json().DeserializeObject(Json().Serialize(plan["regions"]));
 Require(boxes.Length>=3,"需标明脸、发丝、接触区三个精修框");
 for(int i=0;i<3;i++){string name=Path.Combine(dir,"Detail"+i+".jpg");
 Jpeg(Path.Combine(dir,"Master.png"),name,((object[])((Dict)boxes[i])["box"]).Select(x=>Convert.ToDouble(x)).ToArray(),900);views.Add(name);}
 return views.ToArray();}
 static readonly string[] Criteria={"identity","skin","hair","anatomy","cloth","lighting","contact","depth","composition","canon"};
 static int Evaluate(Dict review){
 int total=0;
 foreach(var k in Criteria){
 var e=(Dict)review[k];int score=(int)Num(e["score"],0,10);
 Require(e["evidence"] is string&&((string)e["evidence"]).Trim().Length>=5,"缺少逐项视觉证据");
 total+=score;}
 return total;}
 static bool Pass(Dict r,int score){return score>=93&&Criteria.All(k=>Convert.ToDouble(((Dict)r[k])["score"])>=9)&&r["blockers"] is object[]&&((object[])r["blockers"]).Length==0;}
 static void RunCheck(string dir,string exe,string args,string name,CancellationToken token){
 var info=new ProcessStartInfo(exe,args){WorkingDirectory=dir,CreateNoWindow=true,UseShellExecute=false,RedirectStandardOutput=true,RedirectStandardError=true,RedirectStandardInput=true};
 info.EnvironmentVariables["TEMP"]=info.EnvironmentVariables["TMP"]=Directory.CreateDirectory(Path.Combine(dir,"tmp")).FullName;
 using(var proc=Process.Start(info)){proc.StandardInput.Close();var stdout=proc.StandardOutput.ReadToEndAsync();var stderr=proc.StandardError.ReadToEndAsync();
 using(token.Register(()=>{try{proc.Kill();}catch{}})){if(!proc.WaitForExit(name=="sequence"||name=="solve"?-1:240000)){proc.Kill();throw new InvalidDataException(name+" 超时");}}
 token.ThrowIfCancellationRequested();File.WriteAllText(Path.Combine(dir,name+".log"),stdout.Result+stderr.Result);Require(proc.ExitCode==0,name+" 验证失败");}}
 static void CheckDelivery(string dir,int[] dims,CancellationToken token){
 PS(dir,"verify",0,0);
 RunCheck(dir,Blender(),"--background --factory-startup --disable-autoexec Master.blend --python-exit-code 7 --python verify.py","reopen",token);
 ValidateImage(Path.Combine(dir,"Recheck.png"),new[]{Math.Max(1,dims[0]/2),Math.Max(1,dims[1]/2)},false);
 if(Natron()==null)return;
 RunCheck(dir,Natron(),"-b grade.py 1","grade",token);
 string ntp=Path.Combine(dir,"Grade.ntp");
 ValidateImage(Path.Combine(dir,"Proof.png"),dims,false);
 var xml=File.ReadAllText(ntp);xml=xml.Replace(System.Security.SecurityElement.Escape(dir.Replace('\\','/'))+"/","[Project]/");
 File.WriteAllText(ntp,xml.Replace("[Project]/Proof.png","[Project]/Checked.png"));
 RunCheck(dir,Natron(),"-b -w Write1 Grade.ntp 1","natron-check",token);
 ValidateImage(Path.Combine(dir,"Checked.png"),dims,false);Require(HashFile(Path.Combine(dir,"Proof.png"))==HashFile(Path.Combine(dir,"Checked.png")),"Natron 重开结果不一致");}
 static void Pack(string job,string dir,CancellationToken token){
 var items=Directory.GetFiles(dir).Concat(Directory.GetFiles(job,"input-*")).Concat(new[]{"retrieval.txt","source.png","run.log"}.Select(n=>Path.Combine(job,n))).ToList();
 string fn=Path.Combine(job,"Candidate.zip");
 using(var z=ZipFile.Open(fn,ZipArchiveMode.Create)){foreach(var path in items){token.ThrowIfCancellationRequested();z.CreateEntryFromFile(path,Path.GetFileName(path),CompressionLevel.Fastest);}}
 using(var z=ZipFile.OpenRead(fn)){foreach(var path in items){token.ThrowIfCancellationRequested();using(var f=z.GetEntry(Path.GetFileName(path)).Open())Require(Hash(f)==HashFile(path),"压缩包校验失败");}}
 File.WriteAllText(fn+".sha256",HashFile(fn));}
}
