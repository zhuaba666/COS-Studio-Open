using System;
using System.IO;
using System.Windows;
using System.Threading;
partial class Studio{
 public static int RunIntegration(){
 var app=new Application();var f=new Studio(true);
 f.w.ContentRendered+=async(s,e)=>{
 string job=Directory.CreateDirectory(Path.Combine(Environment.CurrentDirectory,"QA-"+Guid.NewGuid().ToString("N").Substring(0,6))).FullName;
 File.WriteAllText("last-test.txt",job);
 try{
 var img=Path.Combine(job,"test.png");using(var bmp=new System.Drawing.Bitmap(280,360)){
 using(var g=System.Drawing.Graphics.FromImage(bmp)){g.Clear(System.Drawing.Color.Transparent);g.FillEllipse(System.Drawing.Brushes.Coral,90,70,100,220);g.FillEllipse(System.Drawing.Brushes.White,112,100,24,24);}bmp.Save(img,System.Drawing.Imaging.ImageFormat.Png);}
 f.api=new Profile{kind=1,url="http://127.0.0.1:14492/v1",model="test"};
 await f.Produce("办公室",new[]{img},job,CancellationToken.None);
 if(!File.ReadAllText(Path.Combine(job,"retrieval.txt")).Contains("genshin-db"))throw new Exception("missing lookup");
 if(!File.ReadAllText(Path.Combine(job,"status.txt")).Contains("NOT_PASSED · BASELINE_MISSING · R03"))throw new Exception("gate");if(HashFile(Path.Combine(job,"R02","Master.blend"))!=HashFile(Path.Combine(job,"R03","Master.blend")))throw new Exception("reuse");
 if(HashFile(Path.Combine(job,"R02","Master.png"))==HashFile(Path.Combine(job,"R03","Master.png")))throw new Exception("retouch");
 app.Shutdown(0);}catch(Exception ex){File.WriteAllText(Path.Combine(job,"error.txt"),ex.ToString());app.Shutdown(1);}};
 return app.Run(f.w);}}
class Integration{[STAThread]static int Main(){return Studio.RunIntegration();}}