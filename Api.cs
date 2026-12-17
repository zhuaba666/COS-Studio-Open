using System;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Collections.Generic;
using System.Text;
using System.Security.Cryptography;
using System.Net.Http;
using System.Threading;
using System.Web.Script.Serialization;
using System.Linq;
using Dict=System.Collections.Generic.Dictionary<string,object>;
partial class Studio{
 static readonly string cfg=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"COSStudio",System.Security.Principal.WindowsIdentity.GetCurrent().User.Value+".dat");
 public class Profile{public int kind=1;public string url="https://api.openai.com/v1",model="",key="";public bool save;}
 Profile api=new Profile();
 CancellationTokenSource pending;
 static JavaScriptSerializer Json(){return new JavaScriptSerializer{MaxJsonLength=40000000,RecursionLimit=70};}
 static byte[] Crypt(byte[] b,bool protect){return protect?ProtectedData.Protect(b,null,DataProtectionScope.CurrentUser):ProtectedData.Unprotect(b,null,DataProtectionScope.CurrentUser);}
 static Uri Endpoint(Profile p){
 Uri u;if(p.kind<1||p.kind>3||!Uri.TryCreate(p.url,UriKind.Absolute,out u)||u.UserInfo!=""||u.Query!=""||u.Fragment!=""||!(u.Scheme=="https"||u.Scheme=="http"&&(u.Host=="localhost"||u.Host=="127.0.0.1"||u.Host=="[::1]")))throw new Exception("请填写 HTTPS 地址或本机回环地址，不含账号、查询参数或片段。");
 string tail=new[]{"","/chat/completions","/responses","/messages"}[p.kind];
 string s=u.AbsoluteUri.TrimEnd('/');return new Uri(s.EndsWith(tail)?s:s+tail);}
 void InitApi(bool test){
 if(!test){
 
 try{if(File.Exists(cfg))api=Json().Deserialize<Profile>(Encoding.UTF8.GetString(Crypt(File.ReadAllBytes(cfg),false)));}catch{status.Text="无法读取设置，请重新配置";}
 if(api.kind==0)api.kind=1;}
 Click("Ping",async ()=>{try{await Remote("",true);}catch{status.Text="请检查连接设置";}});Click("Settings",Settings);Click("Badge",Settings);RefreshApi();}
 void RefreshApi(){
 write.IsChecked=false;
 B("Badge").Content=api.model==""?"配置 API":api.model.Length>21?api.model.Substring(0,19)+"…":api.model;
 B("Badge").ToolTip=api.model+"  /  "+api.url;
 T("Location","便携工作台     ·     v5.2");
 T("Foot","首图为主体   ·   勾选自动合成以调用 Blender 和 Photoshop");
 T("Sub","添加原片和参考图，描述想要的画面。");}
 void Settings(){
 var d=(Window)XamlReader.Parse(File.ReadAllText("Settings.xaml"));d.Owner=w;
 var type=(ComboBox)d.FindName("Kind");var url=(TextBox)d.FindName("Url");var model=(TextBox)d.FindName("Model");var key=(PasswordBox)d.FindName("Key");var save=(CheckBox)d.FindName("Save");var info=(TextBlock)d.FindName("Info");
 ((ComboBoxItem)type.Items[0]).Visibility=Visibility.Collapsed;
 url.Text=api.url;model.Text=api.model;key.Password=api.key;save.IsChecked=api.save;
 url.TextChanged+=(s,e)=>key.Clear();
 type.SelectionChanged+=(s,e)=>{int i=type.SelectedIndex;((StackPanel)d.FindName("Fields")).Visibility=i==0?Visibility.Collapsed:Visibility.Visible;info.Text=i==0?"使用本机 COS 配置和工程工具。":"服务商可能按调用计费。应用后点击侧栏「测试 API」。";
 if(i==3&&url.Text=="https://api.openai.com/v1")url.Text="https://api.anthropic.com/v1";else if((i==1||i==2)&&url.Text=="https://api.anthropic.com/v1")url.Text="https://api.openai.com/v1";};
 type.SelectedIndex=api.kind;
 ((Button)d.FindName("Apply")).Click+=(s,e)=>{
 var p=new Profile{kind=type.SelectedIndex,url=url.Text.Trim(),model=model.Text.Trim(),key=key.Password.Trim(),save=save.IsChecked==true};
 if(p.kind!=0){try{Endpoint(p);}catch(Exception ex){info.Text=ex.Message;return;}if(p.model==""){info.Text="请输入模型 ID";return;}}
 try{Directory.CreateDirectory(Path.GetDirectoryName(cfg));string secret=p.key;if(!p.save)p.key="";var data=Crypt(Encoding.UTF8.GetBytes(Json().Serialize(p)),true);p.key=secret;File.WriteAllBytes(cfg,data);}catch{info.Text="无法保存加密配置，请检查用户目录权限";return;}
 api=p;RefreshApi();status.Text="已应用";d.Close();};d.ShowDialog();}
 static string Body(Profile p,string text,string[] images){
 bool resp=p.kind==2,claude=p.kind==3;
 var items=new List<object>();items.Add(new{type=resp?"input_text":"text",text=text});
 long size=0;
 foreach(string path in images){
 var f=new FileInfo(path);if(!f.Exists||(size+=f.Length)>16000000)throw new InvalidDataException();
 string ext=f.Extension.ToLowerInvariant();string mime=ext==".jpg"||ext==".jpeg"?"image/jpeg":ext==".png"?"image/png":ext==".webp"?"image/webp":null;
 if(mime==null)throw new InvalidDataException();
 byte[] raw=File.ReadAllBytes(path);if(raw.Length<12||!(mime=="image/jpeg"&&raw[0]==255&&raw[1]==216&&raw[2]==255||mime=="image/png"&&BitConverter.ToString(raw,0,8)=="89-50-4E-47-0D-0A-1A-0A"||mime=="image/webp"&&Encoding.ASCII.GetString(raw,0,4)=="RIFF"&&Encoding.ASCII.GetString(raw,8,4)=="WEBP"))throw new InvalidDataException();
 string b=Convert.ToBase64String(raw),url="data:"+mime+";base64,"+b;
 if(claude)items.Add(new{type="image",source=new{type="base64",media_type=mime,data=b}});
 else if(resp)items.Add(new{type="input_image",image_url=url});else items.Add(new{type="image_url",image_url=new{url=url}});}
 var req=new Dict{{"model",p.model}};req[resp?"input":"messages"]=new[]{new{role="user",content=images.Length==0&&!resp?(object)text:items}};if(claude)req["max_tokens"]=4096;
 return Json().Serialize(req);}
 static string ReadResponse(int kind,string json){
 var d=(Dict)Json().DeserializeObject(json);var sb=new StringBuilder();
 if(kind==1)return (string)((Dict)((Dict)((object[])d["choices"])[0])["message"])["content"];
 foreach(Dict msg in (object[])d[kind==2?"output":"content"]){
 if(kind==3){if(msg.ContainsKey("text"))sb.AppendLine((string)msg["text"]);}
 else if(msg.ContainsKey("content"))foreach(Dict item in (object[])msg["content"])if(item.ContainsKey("text"))sb.AppendLine((string)item["text"]);}
 return sb.ToString();}
 async System.Threading.Tasks.Task Remote(string input,bool check){
 var p=api;if(p.model==""){Settings();return;}
 var target=Endpoint(p);var images=check?new string[0]:files.ToArray();
 if((check||images.Length>0)&&MessageBox.Show((check?"发送简短测试，可能计费。":"将上传以下原图，可能含定位等元数据。\n"+string.Join("\n",images))+"\n\n"+target.AbsoluteUri+"\n"+p.model,"确认发送",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
 if(!check)Remember(input,false);Output();Busy(true);log.Clear();status.Text="请求中";pending=new CancellationTokenSource(TimeSpan.FromMinutes(5));
 try{
 var token=pending.Token;
 using(var client=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false}){Timeout=Timeout.InfiniteTimeSpan})
 using(var msg=new HttpRequestMessage(HttpMethod.Post,target)){
 if(p.kind==3)msg.Headers.Add("anthropic-version","2023-06-01");
 if(p.key!="")msg.Headers.Add(p.kind==3?"x-api-key":"Authorization",p.kind==3?p.key:"Bearer "+p.key);
 string payload=await System.Threading.Tasks.Task.Run(()=>Body(p,check?"Reply OK":input,images));token.ThrowIfCancellationRequested();
 msg.Content=new StringContent(payload,Encoding.UTF8,"application/json");client.MaxResponseContentBufferSize=8000000;
 using(var response=await client.SendAsync(msg,token)){
 if(!response.IsSuccessStatusCode){status.Text="请求失败";log.Text="HTTP "+(int)response.StatusCode+"  请检查协议、服务地址、密钥、模型权限和额度。";return;}
 string result=ReadResponse(p.kind,await response.Content.ReadAsStringAsync());if(string.IsNullOrWhiteSpace(result))throw new FormatException();
 log.Text=p.key.Length>0?result.Replace(p.key,"[已隐藏]"):result;status.Text=check?"连接正常":"已收到回复";}}}
 catch(OperationCanceledException){status.Text="已取消或超时";}
 catch(InvalidDataException){status.Text="素材无效";log.Text="请选择有效 JPG、PNG、WebP，合计不超过 16 MB。";}
 catch(Exception){status.Text="请求失败";log.Text="请检查网络、证书、图片读取权限和服务响应格式。";}
 finally{pending.Dispose();pending=null;Busy(false);}}
}