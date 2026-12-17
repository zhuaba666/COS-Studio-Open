using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Threading.Tasks;
partial class Studio{
 [STAThread]static void TestMainDummy(){}
 [STAThread]public static int Smoke(){
 var app=new Application();var f=new Studio(true);f.api.kind=1;f.RefreshApi();
 f.w.ContentRendered+=async(s,e)=>{
 try{
 var v=new System.Collections.Generic.Dictionary<string,object>();
 foreach(string k in Criteria)v[k]=new System.Collections.Generic.Dictionary<string,object>{{"score",10},{"evidence","simulated evidence"}};
 v["blockers"]=new object[0];if(!Pass(v,Evaluate(v)))throw new Exception("gate-positive");
 v["blockers"]=new object[]{"geometry"};if(Pass(v,Evaluate(v)))throw new Exception("gate-blocker");
 v["blockers"]=new object[0];((System.Collections.Generic.Dictionary<string,object>)v["skin"])["score"]=8;
 if(Pass(v,Evaluate(v)))throw new Exception("gate-score");
 var frame=new System.Collections.Generic.Dictionary<string,object>{{"composition",9},{"material",10},{"lighting",9},{"plastic",false},{"cameraMismatch",false},{"evidence","synthetic pilot test"}};
 var report=new System.Collections.Generic.Dictionary<string,object>{{"frames",new object[]{frame,frame,frame}}};
 if(!Aligned(report))throw new Exception("video positive");
 foreach(var key in new[]{"plastic","cameraMismatch"}){frame[key]=true;if(Aligned(report))throw new Exception(key);frame[key]=false;}
 report["frames"]=new object[]{frame,frame};if(Aligned(report))throw new Exception("missing pilot");
 var queued=f.w.Dispatcher.BeginInvoke(new Action(()=>{foreach(Window z in app.Windows)if(z!=f.w){((TextBox)z.FindName("Url")).Text="http://127.0.0.1:14491/v1";if(((PasswordBox)z.FindName("Key")).Password!="")throw new Exception("key");z.Close();break;}}));
 f.Settings();
 for(int i=1;i<=3;i++){
 f.api=new Profile{kind=i,url="http://127.0.0.1:14491/v1",model="other-测试"};
 if(!Body(f.api,"test",new[]{"Preview.png"}).Contains("iVBOR"))throw new Exception("image");
 await f.Remote("模型测试",false);
 if(!f.log.Text.Contains("通过")||f.log.Text.Contains("synthetic"))throw new Exception(f.log.Text);}
 f.api.url="http://127.0.0.1:14491/error";await f.Remote("模拟",false);if(!f.log.Text.Contains("401"))throw new Exception("401");
 f.api.url="http://example.org";try{Endpoint(f.api);throw new InvalidOperationException();}catch(InvalidOperationException){throw;}catch{}
 if(Crypt(Crypt(new byte[]{9},true),false)[0]!=9)throw new Exception("dpapi");
 app.Shutdown(0);}catch(Exception ex){File.WriteAllText("test-failure.txt",ex.ToString());app.Shutdown(1);}};
 return app.Run(f.w);}
}
class Tests{[STAThread]static int Main(){return Studio.Smoke();}}