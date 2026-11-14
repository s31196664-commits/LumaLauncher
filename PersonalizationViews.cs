using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

namespace LumaLauncher;
public partial class MainWindow
{
 BitmapSource? backgroundImage;
 void ApplyPersonalization(bool reload=false)
 {
  if(reload)backgroundImage=BackgroundStore.Load(settings.BackgroundImage,Settings.Base);
  bool custom=backgroundImage!=null;
  settings.BackgroundTransparency=BackgroundStore.Transparency(settings.BackgroundTransparency);
  WindowSurface.Background=custom?new ImageBrush(backgroundImage){Stretch=Stretch.UniformToFill,Opacity=1-settings.BackgroundTransparency/100}:Brushes.Transparent;
  Resources["Panel"]=Brush(custom?"#DF1B2231":"#1B2231");
  SidebarSurface.Background=Brush(custom?"#EB171E2B":"#171E2B");
  HomeGameCard.Background=Brush(custom?"#DD1B2632":"#1B2632");
  HeroGradient.Visibility=HeroMountains.Visibility=custom?Visibility.Collapsed:Visibility.Visible;
  HeroPanel.Background=custom?Brushes.Transparent:Brush("#23394A");
 }
 Border PersonalizationCard()
 {
  var preview=new Image{Source=backgroundImage,Stretch=Stretch.UniformToFill,Height=140};
  var previewBox=new Border{CornerRadius=new(10),ClipToBounds=true,Background=Brush("#111722"),Child=preview,Margin=new(0,14,0,12)};
  var name=Text(backgroundImage==null?"当前使用微光默认背景":"已设置自定义背景 · 图片随便携目录保存",11,Muted);
  var amount=Text("",12,Mint);var slider=new Slider{Minimum=0,Maximum=100,Value=BackgroundStore.Transparency(settings.BackgroundTransparency),TickFrequency=1,IsSnapToTickEnabled=true,IsEnabled=backgroundImage!=null,ToolTip="0% 完全显示图片，100% 隐藏图片"};
  System.Windows.Automation.AutomationProperties.SetName(slider,"背景透明度");
  void Update(){amount.Text="背景透明度  "+slider.Value.ToString("0")+"%";preview.Opacity=1-slider.Value/100;previewBox.Visibility=backgroundImage==null?Visibility.Collapsed:Visibility.Visible;}
  var saveTimer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(300)};
  saveTimer.Tick+=(_,_)=>{saveTimer.Stop();try{settings.Save();}catch(Exception ex){Status("背景设置保存失败："+ex.Message);}};
  slider.ValueChanged+=(_,_)=>{settings.BackgroundTransparency=slider.Value;ApplyPersonalization();Update();saveTimer.Stop();saveTimer.Start();};
  var choose=Button("选择背景图片",()=>
  {
   var dialog=new OpenFileDialog{Title="选择微光背景",Filter="背景图片|*.png;*.jpg;*.jpeg;*.bmp|所有文件|*.*"};if(dialog.ShowDialog(this)!=true)return;
   var previous=settings.BackgroundImage;var next=BackgroundStore.Import(dialog.FileName,Settings.Base);
   try{settings.BackgroundImage=next;settings.Save();}catch{settings.BackgroundImage=previous;BackgroundStore.Remove(next,Settings.Base);throw;}
   ApplyPersonalization(true);preview.Source=backgroundImage;slider.IsEnabled=true;name.Text="已设置自定义背景 · 图片随便携目录保存";Update();
   try{BackgroundStore.Remove(previous,Settings.Base);}catch{}
   Status("自定义背景已保存");
  },true);
  var reset=Button("恢复默认背景",()=>
  {
   var previous=settings.BackgroundImage;settings.BackgroundImage="";
   try{settings.Save();}catch{settings.BackgroundImage=previous;throw;}
   ApplyPersonalization(true);preview.Source=null;slider.IsEnabled=false;name.Text="当前使用微光默认背景";Update();
   try{BackgroundStore.Remove(previous,Settings.Base);}catch{}
   Status("已恢复默认背景");
  });
  var card=Card(Column(Text("个性化",18),Row(choose,reset),name,previewBox,amount,slider,Text("调整后立即预览并自动保存。0% 完全显示图片，100% 隐藏图片。",11,Muted)));
  card.Unloaded+=(_,_)=>{if(saveTimer.IsEnabled){saveTimer.Stop();try{settings.Save();}catch{}}};
  Update();return card;
 }
}
