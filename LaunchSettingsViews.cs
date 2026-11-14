using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;

namespace LumaLauncher;
public partial class MainWindow
{
 record SettingChoice(string Key,string Label){public override string ToString()=>Label;}
 record JavaChoice(string Path,string Label){public override string ToString()=>Label;}
 Border JavaSettingsCard()
 {
  var picker=new ComboBox{HorizontalContentAlignment=HorizontalAlignment.Stretch};var message=Text("正在检测设备已有的 Java…",11,Muted);bool filling=true;
  var style=new Style(typeof(ComboBoxItem),(Style)FindResource(typeof(ComboBoxItem)));style.Setters.Add(new Setter(ToolTipProperty,new Binding(nameof(JavaChoice.Path))));picker.ItemContainerStyle=style;
  var initial=new JavaChoice(settings.JavaPath,settings.JavaPath==""?"自动选择 · 匹配游戏所需版本":"已保存的 Java · "+settings.JavaPath);picker.ItemsSource=new[]{initial};picker.SelectedIndex=0;
  var cancel=new CancellationTokenSource();Border? card=null;
  async Task Detect(bool refresh)
  {
   picker.IsEnabled=false;message.Text="正在检测本机 Java 与微光已有运行环境…";
   try
   {
    var runtimes=await Task.Run(()=>JavaDiscovery.Scan(refresh,cancel.Token),cancel.Token);cancel.Token.ThrowIfCancellationRequested();var choices=new List<JavaChoice>{new("","自动选择 · 优先使用设备已有的匹配 Java")};choices.AddRange(runtimes.Select(x=>new JavaChoice(x.Path,x+" · "+Path.GetFileName(Path.GetDirectoryName(Path.GetDirectoryName(x.Path))))));
    if(settings.JavaPath!=""&&!choices.Any(x=>x.Path.Equals(settings.JavaPath,StringComparison.OrdinalIgnoreCase)))choices.Add(new(settings.JavaPath,"已保存的 Java · "+settings.JavaPath));
    filling=true;picker.ItemsSource=choices;picker.SelectedItem=choices.FirstOrDefault(x=>x.Path.Equals(settings.JavaPath,StringComparison.OrdinalIgnoreCase))??choices[0];filling=false;
    message.Text="检测到 "+runtimes.Count+" 个 Java · 自动选择会匹配游戏所需版本，缺少时再下载便携 Java。";
   }
   catch(OperationCanceledException){}catch(Exception ex){message.Text="检测未完成："+ex.Message;}
   finally{picker.IsEnabled=true;}
  }
  picker.SelectionChanged+=(_,_)=>{if(filling||picker.SelectedItem is not JavaChoice choice)return;settings.JavaPath=choice.Path;settings.Save();picker.ToolTip=choice.Path==""?"按游戏所需主版本自动选择兼容的 64 位 Java":choice.Path;Status(choice.Path==""?"Java 已设为自动选择":"已选择设备上的 Java");};
  card=Card(Column(Text("Java 运行环境",18),picker,message,Row(AsyncButton("重新检测",()=>Detect(true))),Text("此设置用于 Java 版；基岩版使用 Windows 自身的游戏运行环境。",11,Muted)));card.Unloaded+=(_,_)=>cancel.Cancel();_=Detect(false);return card;
 }
 Border GameWindowCard()
 {
  var options=new[]{new SettingChoice("default","默认"),new SettingChoice("fullscreen","全屏"),new SettingChoice("launcher","与启动器尺寸一致"),new SettingChoice("custom","自定义尺寸"),new SettingChoice("maximized","最大化")};
  var mode=new ComboBox{ItemsSource=options,SelectedItem=options.FirstOrDefault(x=>x.Key==settings.GameWindowMode)??options[0]};var title=new TextBox{Text=settings.GameWindowTitle,MaxLength=128};var custom=new TextBox{Text=settings.GameCustomInfo,MaxLength=64};
  var width=new TextBox{Text=settings.GameWindowWidth.ToString(),Width=110};var height=new TextBox{Text=settings.GameWindowHeight.ToString(),Width=110};var dimensions=Row(Text("宽",12,Muted),width,Text("× 高",12,Muted),height,Text("像素",12,Muted));dimensions.Visibility=settings.GameWindowMode=="custom"?Visibility.Visible:Visibility.Collapsed;
  mode.SelectionChanged+=(_,_)=>{dimensions.Visibility=(mode.SelectedItem as SettingChoice)?.Key=="custom"?Visibility.Visible:Visibility.Collapsed;if(dimensions.Visibility==Visibility.Visible)Entrance(dimensions);};
  var form=new StackPanel();Field(form,"游戏窗口大小",mode);form.Children.Add(dimensions);Field(form,"游戏窗口标题",title,"留空使用游戏默认标题；填写后应用于下次启动的 Java 游戏窗口。");Field(form,"自定义信息",custom,"留空保留原版版本类型；填写后传入游戏的版本类型信息，显示方式取决于游戏版本。");
  form.Children.Add(Row(Button("保存游戏外观",()=>
  {
   if((mode.SelectedItem as SettingChoice)?.Key=="custom"&&(!int.TryParse(width.Text,out var w)||!int.TryParse(height.Text,out var h)||w<640||w>7680||h<360||h>4320))throw new IOException("自定义宽度应为 640–7680，高度应为 360–4320 像素。");
   settings.GameWindowMode=(mode.SelectedItem as SettingChoice)?.Key??"default";if(int.TryParse(width.Text,out var parsedWidth))settings.GameWindowWidth=parsedWidth;if(int.TryParse(height.Text,out var parsedHeight))settings.GameWindowHeight=parsedHeight;settings.GameWindowTitle=title.Text.Trim();settings.GameCustomInfo=custom.Text.Trim();settings.Save();Status("游戏外观已保存，下次启动生效。");
  },true)));return Card(Column(Text("游戏窗口与信息",18),Text("适用于 Java 版，基岩版的窗口外观在游戏内调整。",11,Muted),form));
 }
 Border PerformanceCard()
 {
  var choices=new[]{new SettingChoice("high","高 · 优先保证游戏运行"),new SettingChoice("normal","中 · 平衡（默认）"),new SettingChoice("low","低 · 优先保证其他程序运行")};
  var priority=new ComboBox{ItemsSource=choices,SelectedItem=choices.FirstOrDefault(x=>x.Key==settings.GamePriority)??choices[1]};priority.SelectionChanged+=(_,_)=>{settings.GamePriority=(priority.SelectedItem as SettingChoice)?.Key??"normal";settings.Save();Status("进程优先级已保存，下次启动 Java 游戏生效。");};
  return Card(Column(Text("进程优先级",18),priority,Text("高：游戏优先，可能影响其他程序响应。中：平衡分配。低：适合挂机，游戏可能出现卡顿。",12,Muted),Text("仅作用于微光新启动的 Java 游戏进程。",11,Muted)));
 }
}
