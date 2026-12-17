using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using System.Collections.Generic;
partial class Studio{
 Window w;TextBox task,log;TextBlock status;CheckBox write;bool searching;
 List<string> files=new List<string>();
 FrameworkElement F(string n){return (FrameworkElement)w.FindName(n);}
 Button B(string n){return (Button)F(n);}
 void Show(string n,bool yes){F(n).Visibility=yes?Visibility.Visible:Visibility.Collapsed;}
 void T(string n,string s){((TextBlock)F(n)).Text=s;}
 void Click(string n,Action a){B(n).Click+=(s,e)=>{try{a();}catch(Exception x){MessageBox.Show(x.Message);}};}
 string draft="",query="";
 void Home(bool find){
 if(searching)query=task.Text;else draft=task.Text;
 searching=find;task.Text=find?query:draft;
 Show("Home",true);Show("Output",false);Show("Cards",!find);Show("Tools",!find);Show("Files",!find&&files.Count>0);
 T("Hero",find?"查找角色资料":"今天想创作什么？");T("Page",find?"知识库检索":"创作工作台");
 T("Sub",find?"按角色名或游戏名检索本地资料。":"拖入素材，描述你想要的画面。");
 T("Hint",find?"输入关键词，例如「合成测试样例」":"描述任务，或从下方选择一个创作方向…");
 if(!find)RefreshApi(); B("Go").Content=find?"检索   ↑":"发送任务   ↑";
 foreach(string n in new[]{"Find","New","Logs"})B(n).Background=n==(find?"Find":"New")?Brush("#E4E0FF"):Brushes.Transparent;
 task.Focus();}
 void Output(){Show("Home",false);Show("Output",true);T("Page","运行记录");foreach(string n in new[]{"Find","New","Logs"})B(n).Background=n=="Logs"?Brush("#E4E0FF"):Brushes.Transparent;}
 Brush Brush(string s){return (Brush)new BrushConverter().ConvertFromString(s);}
 void Add(string[] names){
 files=files.Concat(names).Distinct().ToList();T("Names",files.Count+" 项    "+string.Join("    ·    ",files.Select(Path.GetFileName)));F("Names").ToolTip=string.Join("\n",files);Show("Files",files.Count>0&&!searching);}
 void Append(string s){if(s!=null)w.Dispatcher.BeginInvoke(new Action(()=>{if(log.Text.Length>180000)log.Text=log.Text.Substring(80000);log.AppendText(s+Environment.NewLine);log.ScrollToEnd();}));}
 void Busy(bool b){B("Lounge").IsEnabled=B("Video").IsEnabled=B("Baseline").IsEnabled=B("Ping").IsEnabled=!b;B("Badge").IsEnabled=B("Settings").IsEnabled=B("Go").IsEnabled=B("Check").IsEnabled=!b;Show("Stop",b);}
 void Remember(string input,bool find){
 var saved=files.ToArray();var btn=new Button{Content=new TextBlock{Text=input.Split('\n')[0],TextTrimming=TextTrimming.CharacterEllipsis},HorizontalContentAlignment=HorizontalAlignment.Left,FontSize=13,ToolTip=input};
 btn.Click+=(s,e)=>{Home(find);task.Text=input;if(!find){files.Clear();Add(saved);}write.IsChecked=false;};
 Show("Empty",false);((StackPanel)F("Recent")).Children.Insert(0,btn);}
 void Art(){
 var canvas=(Canvas)F("Art");
 for(int j=0;j<27;j++){
 var line=new System.Windows.Shapes.Polyline{StrokeThickness=1.2,Opacity=.68};
 var g=new LinearGradientBrush();g.StartPoint=new Point(0,0);g.EndPoint=new Point(1,0);
 g.GradientStops.Add(new GradientStop(Colors.Transparent,0));g.GradientStops.Add(new GradientStop(Color.FromRgb(95,180,255),.29));g.GradientStops.Add(new GradientStop(Color.FromRgb(113,65,243),.5));g.GradientStops.Add(new GradientStop(Color.FromRgb(233,135,215),.7));g.GradientStops.Add(new GradientStop(Colors.Transparent,1));line.Stroke=g;
 for(int i=0;i<=600;i+=2){double x=(i-300)/88.0;line.Points.Add(new Point(i,50+Math.Exp(-x*x*.42)*(39*Math.Sin(2.85*x+j*.107)+.5*(j-13))));}canvas.Children.Add(line);}}
 Studio(bool test){
 w=(Window)XamlReader.Parse(File.ReadAllText("Main.xaml"));task=(TextBox)F("Task");log=(TextBox)F("Log");status=(TextBlock)F("Status");write=(CheckBox)F("Write");
 Click("Lounge",Lounge);Click("Video",Video);Click("Baseline",ChooseBaseline);Art();Busy(false);log.Text="本次会话暂无运行记录。";task.TextChanged+=(s,e)=>Show("Hint",task.Text.Length==0);
 Click("Find",()=>Home(true));Click("New",()=>{Home(false);task.Clear();files.Clear();Add(new string[0]);write.IsChecked=false;});Click("Logs",Output);Click("Back",()=>Home(searching));
 Click("Check",()=>Start("check"));Click("Folder",()=>Process.Start("explorer.exe","\""+(latest??Directory.CreateDirectory(root).FullName)+"\""));
 Click("Clear",()=>{files.Clear();Add(new string[0]);});Click("Attach",()=>{var d=new OpenFileDialog{Multiselect=true,InitialDirectory=Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)};if(d.ShowDialog()==true)Add(d.FileNames);});
 write.Checked+=(s,e)=>B("Go").Content="启动合成";write.Unchecked+=(s,e)=>B("Go").Content="发送任务";Click("Go",()=>Start(searching?"search":write.IsChecked==true?"write":"read"));Click("Stop",Stop);
 var presets=new[]{"保留原片人物身份和姿态，精修发丝、肤质与服装细节，检查手臂和关节的自然度。","用 Blender 搭建与原片透视一致的场景，统一接触阴影、反射与透光，保留可编辑工程。","只读检查成图与冻结验收标准的差异，核对 Blender、PSD、合成文件和外部依赖，列出缺项。"};
 for(int i=0;i<3;i++){int k=i;Click("Preset"+i,()=>{task.Text=presets[k];task.Focus();task.CaretIndex=task.Text.Length;write.IsChecked=false;});}
 w.PreviewDragOver+=(s,e)=>{e.Effects=DragDropEffects.Copy;e.Handled=true;};
 w.PreviewDrop+=(s,e)=>{if(e.Data.GetDataPresent(DataFormats.FileDrop)){Home(false);Add((string[])e.Data.GetData(DataFormats.FileDrop));e.Handled=true;}};
 w.PreviewKeyDown+=(s,e)=>{if(e.Key==System.Windows.Input.Key.Enter&&System.Windows.Input.Keyboard.Modifiers==System.Windows.Input.ModifierKeys.Control&&F("Home").IsVisible&&B("Go").IsEnabled){e.Handled=true;B("Go").RaiseEvent(new RoutedEventArgs(Button.ClickEvent));}};
 w.Closing+=(s,e)=>{if(pending!=null){e.Cancel=true;MessageBox.Show("请先停止当前任务或等它结束。");}};
 InitApi(test);Home(false);}
 [STAThread]static void Main(string[] args){
 Directory.SetCurrentDirectory(AppDomain.CurrentDomain.BaseDirectory);
 try{if(args.Contains("--test-video-review")){VideoGateSelfTest();return;}
 var app=new Application();var f=new Studio(args.Contains("--test"));
 if(args.Contains("--test"))f.w.ContentRendered+=async(s,e)=>{
 var bmp=new RenderTargetBitmap((int)((UIElement)f.w.Content).RenderSize.Width,(int)((UIElement)f.w.Content).RenderSize.Height,96,96,PixelFormats.Pbgra32);bmp.Render((Visual)f.w.Content);
 var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(bmp));using(var stream=File.Create("Preview.png"))enc.Save(stream);
 f.Start("check");while(f.pending!=null)await System.Threading.Tasks.Task.Delay(100);bool ok=f.log.Text.Contains("本地向量检索正常");
 f.Home(true);f.task.Text="合成测试样例";f.Start("search");while(f.pending!=null)await System.Threading.Tasks.Task.Delay(100);app.Shutdown(ok&&f.log.Text.Contains("合成测试样例")?0:1);};
 Environment.ExitCode=app.Run(f.w);}catch(Exception e){File.WriteAllText("startup-error.txt",e.ToString());Environment.ExitCode=2;}}
 async void Start(string mode){
 string input=task.Text.Trim();if(mode!="check"&&input.Length==0){task.Focus();status.Text="请先输入任务或关键词";return;}
 if(mode=="search"&&input.Length>100){status.Text="请输入 100 字以内的关键词";return;}
 try{
 if(mode=="check"){Output();log.Text=Diagnostics();status.Text="本地检测完成";return;}
 if(mode=="search"){Remember(input,true);Output();log.Text=Lookup(input);if(log.Text=="")log.Text="未命中";status.Text="检索完成";return;}
 if(mode=="write")await Flow(input);else await Remote(input,false);
 }catch(Exception ex){status.Text=ex.GetType().Name;}
 }
 void Stop(){if(pending!=null){pending.Cancel();status.Text="取消中 · 等待当前工具安全退出";}}
}