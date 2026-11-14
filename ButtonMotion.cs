using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace LumaLauncher;
public static class ButtonMotion
{
 public static readonly DependencyProperty EnabledProperty=DependencyProperty.RegisterAttached("Enabled",typeof(bool),typeof(ButtonMotion),new PropertyMetadata(false,Changed));
 public static bool GetEnabled(DependencyObject o)=>(bool)o.GetValue(EnabledProperty);
 public static void SetEnabled(DependencyObject o,bool value)=>o.SetValue(EnabledProperty,value);
 static void Changed(DependencyObject o,DependencyPropertyChangedEventArgs e)
 {
  if(o is not Button button||e.NewValue is not true)return;
  ScaleTransform? scale=null;TranslateTransform? offset=null;
  void Ready()
  {
   if(scale!=null||!button.RenderTransform.Value.IsIdentity)return;
   scale=new ScaleTransform();offset=new TranslateTransform();var group=new TransformGroup();group.Children.Add(scale);group.Children.Add(offset);button.RenderTransform=group;button.RenderTransformOrigin=new(.5,.5);
  }
  void Move(double amount,double lift,int duration)
  {
   Ready();if(scale==null||offset==null)return;
   bool animate=SmoothScroll.AnimationsEnabled&&SystemParameters.ClientAreaAnimation;
   scale.BeginAnimation(ScaleTransform.ScaleXProperty,animate?new DoubleAnimation(amount,TimeSpan.FromMilliseconds(duration)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}}:null);
   scale.BeginAnimation(ScaleTransform.ScaleYProperty,animate?new DoubleAnimation(amount,TimeSpan.FromMilliseconds(duration)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}}:null);
   offset.BeginAnimation(TranslateTransform.YProperty,animate?new DoubleAnimation(lift,TimeSpan.FromMilliseconds(duration)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}}:null);
   if(!animate){scale.ScaleX=scale.ScaleY=1;offset.Y=0;}
  }
  button.Loaded+=(_,_)=>Ready();button.MouseEnter+=(_,_)=>Move(1.008,-1,180);button.MouseLeave+=(_,_)=>Move(1,0,230);
  button.PreviewMouseLeftButtonDown+=(_,_)=>Move(.988,0,90);button.PreviewMouseLeftButtonUp+=(_,_)=>Move(button.IsMouseOver?1.008:1,button.IsMouseOver?-1:0,180);
  button.Unloaded+=(_,_)=>Move(1,0,0);
 }
}
