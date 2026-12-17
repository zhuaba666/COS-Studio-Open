using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Imaging;
partial class Studio{
 bool Inspect(string folder){
  var win=new Window{Title="左侧原片  /  右侧 Cycles · 首、中、尾",Owner=w,Width=930,Height=Math.Min(980,SystemParameters.WorkArea.Height*.95),WindowStartupLocation=WindowStartupLocation.CenterOwner};
  var dock=new DockPanel();win.Content=dock;
  var button=new Button{Content="已核对三组构图、材质和光影，机位一致且无明显塑料感 · 检查数值并渲染",Height=48};
  button.Click+=(s,e)=>win.DialogResult=true;
  DockPanel.SetDock(button,Dock.Bottom);dock.Children.Add(button);
  dock.Children.Add(new Image{Source=new BitmapImage(new Uri(Path.Combine(folder,"pairs.jpg")))});
  return win.ShowDialog()==true;
 }
 async void Lounge(){
  if(pending!=null)return;
  if(Python()==null||Blender()==null||root.StartsWith("C:",StringComparison.OrdinalIgnoreCase)){MessageBox.Show("请检查 Python、Blender 和非 C 盘工程目录。");return;}
  var picker=new Microsoft.Win32.OpenFileDialog{Title="选择 Stanford Lounge 数据集，复测第 1941–1965 帧",Filter="Stanford Lounge|lounge_trajectory.log"};
  if(picker.ShowDialog()!=true)return;
  var src=Path.GetDirectoryName(picker.FileName);
  if(!Directory.Exists(Path.Combine(src,"color"))||!Directory.Exists(Path.Combine(src,"depth"))){MessageBox.Show("缺少 color 或 depth 目录。");return;}
  Busy(true);Output();log.Clear();pending=new CancellationTokenSource();var token=pending.Token;
  try{
   latest=Directory.CreateDirectory(Path.Combine(root,"Lounge-"+Guid.NewGuid().ToString("N"))).FullName;
   string dir=Path.Combine(latest,"Shot");
   File.Copy("rgbd_fit.py",Path.Combine(latest,"rgbd_fit.py"));
   Step(latest,"读取实拍序列与相机记录，留出首中尾三帧");
   await Task.Run(()=>RunCheck(latest,Python(),"-B rgbd_fit.py \""+src+"\" Shot 1941 25","fit",token));
   foreach(string n in new[]{"rgbd_check.py","motion.py","cycles_policy.py","structures.py"})File.Copy(n,Path.Combine(dir,n));
   File.Copy("rgbd_scene.py",Path.Combine(dir,"scene.py"));
   Step(latest,"Cycles 渲染三张试帧");
   await Task.Run(()=>Render(dir,"Master",token));
   await Task.Run(()=>RunCheck(dir,Python(),"-B rgbd_check.py .","metrics",token));
   log.AppendText(File.ReadAllText(Path.Combine(dir,"metrics.json"))+"\n");
   token.ThrowIfCancellationRequested();
   if(!Inspect(dir)){Step(latest,"未确认对齐，保留测试帧");return;}
   await Task.Run(()=>RunCheck(dir,Python(),"-B rgbd_check.py . --approve","gate",token));
   Step(latest,"正在渲染 25 帧");
   await Task.Run(()=>RunCheck(dir,Blender(),"--background --factory-startup --disable-autoexec Camera.blend --python-exit-code 7 --python motion.py","sequence",token));
   for(int i=1;i<=25;i++)ValidateImage(Path.Combine(dir,"frames",i.ToString("D6")+".png"),new[]{960,720},false);
   Step(latest,"25 帧已验证 · "+dir);
  }catch(Exception ex){status.Text=token.IsCancellationRequested?"已取消":"复测中断";log.AppendText(ex.Message+"\n"+latest);}
  finally{pending.Dispose();pending=null;Busy(false);}
 }
}