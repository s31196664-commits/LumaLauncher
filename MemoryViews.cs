using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace LumaLauncher;
public partial class MainWindow
{
 Border MemoryCard()
 {
  var initial=MemoryBudget.Read();var auto=new RadioButton{Content="自动配置",GroupName="memory",IsChecked=settings.AutoMemory};var custom=new RadioButton{Content="自定义",GroupName="memory",IsChecked=!settings.AutoMemory};
  var slider=new Slider{Minimum=512,Maximum=MemoryBudget.Maximum(initial),Value=MemoryBudget.Manual(settings.MemoryMb,initial),TickFrequency=256,IsSnapToTickEnabled=true,MinWidth=320,VerticalAlignment=VerticalAlignment.Center,IsEnabled=!settings.AutoMemory,ToolTip="拖动调整游戏最大内存，单位为 MB"};
  var amount=Text("",14,Mint);amount.Width=90;amount.VerticalAlignment=VerticalAlignment.Center;var controls=new Grid();controls.ColumnDefinitions.Add(new(){Width=new GridLength(145)});controls.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});controls.ColumnDefinitions.Add(new(){Width=new GridLength(90)});controls.Children.Add(custom);Grid.SetColumn(slider,1);controls.Children.Add(slider);Grid.SetColumn(amount,2);controls.Children.Add(amount);
  var optimize=new CheckBox{Content="启动游戏前进行内存优化",IsChecked=settings.OptimizeMemory,ToolTip="仅回收启动器自身的闲置内存，不结束其他程序。"};var tip=Text("",11,Muted);tip.Margin=new(0,7,0,15);
  var used=Text("",17);var allocated=Text("",17,Mint);var captions=new Grid();captions.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});captions.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});var u=Text("已使用内存",11,Muted);var a=Text("游戏分配",11,Muted);Grid.SetColumn(a,1);captions.Children.Add(u);captions.Children.Add(a);var values=new Grid();values.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});values.ColumnDefinitions.Add(new(){Width=new GridLength(1,GridUnitType.Star)});values.Children.Add(used);Grid.SetColumn(allocated,1);values.Children.Add(allocated);
  var bar=new Grid{Height=8,Margin=new(0,10,0,10),ClipToBounds=true,ToolTip="深色为系统已用，薄荷绿为计划分配，余下为可用内存。"};for(int i=0;i<3;i++)bar.ColumnDefinitions.Add(new());foreach(var (index,color) in new[]{(0,"#467E82"),(1,"#8CE8C2"),(2,"#303E50")}){var b=new Border{Background=Brush(color)};Grid.SetColumn(b,index);bar.Children.Add(b);}
  var help=Text("自动配置会根据系统可用内存、加载器与模组数量，在每次启动前重新计算。Java 版使用此分配，基岩版由系统与游戏管理内存。",11,Muted);help.Margin=new(0,12,0,0);var panel=Column(Text("内存分配",18),auto,controls,optimize,tip,captions,bar,values,help);var card=Card(panel);
  void Update()
  {
   var snapshot=MemoryBudget.Read();var budget=MemoryBudget.Allocation(settings,Selected,snapshot);slider.IsEnabled=!settings.AutoMemory;amount.Text=(settings.MemoryMb/1024.0).ToString("0.##")+" GB";
   used.Text=$"{snapshot.UsedMb/1024.0:0.0} GB / {snapshot.TotalMb/1024.0:0.0} GB";allocated.Text=$"{budget/1024.0:0.0} GB"+(settings.AutoMemory?" · 自动":" · 自定义");
   bar.ColumnDefinitions[0].Width=new GridLength(Math.Max(1,snapshot.UsedMb),GridUnitType.Star);bar.ColumnDefinitions[1].Width=new GridLength(Math.Max(1,Math.Min(budget,snapshot.AvailableMb)),GridUnitType.Star);bar.ColumnDefinitions[2].Width=new GridLength(Math.Max(1,snapshot.AvailableMb-budget),GridUnitType.Star);
   tip.Text=budget>snapshot.AvailableMb?"当前可用内存低于自定义分配量，建议降低分配或使用自动配置。":"当前可用 "+(snapshot.AvailableMb/1024.0).ToString("0.0")+" GB · "+(Selected?.Id??"尚未选择游戏版本");
  }
  auto.Checked+=(_,_)=>{settings.AutoMemory=true;settings.Save();Update();};custom.Checked+=(_,_)=>{settings.AutoMemory=false;settings.Save();Update();};slider.ValueChanged+=(_,_)=>{settings.MemoryMb=(int)slider.Value;settings.Save();Update();};optimize.Click+=(_,_)=>{settings.OptimizeMemory=optimize.IsChecked==true;settings.Save();};
  var timer=new DispatcherTimer{Interval=TimeSpan.FromSeconds(2)};timer.Tick+=(_,_)=>Update();card.Loaded+=(_,_)=>timer.Start();card.Unloaded+=(_,_)=>timer.Stop();Update();return card;
 }
}
