using System.Collections.Specialized;
using System.ComponentModel;
using System.Windows;
using System.Windows.Media.Animation;

namespace LumaLauncher;
public partial class MainWindow
{
 readonly HashSet<Transfer> observedTransfers=[];int noticeRevision;
 void InitializeDownloadFeedback(){transfers.CollectionChanged+=TransfersChanged;RefreshDownloadBadge();}
 void TransfersChanged(object? sender,NotifyCollectionChangedEventArgs e)
 {
  foreach(var previous in observedTransfers.Where(t=>!transfers.Contains(t)).ToArray()){previous.PropertyChanged-=TransferChanged;observedTransfers.Remove(previous);}
  foreach(var current in transfers)if(observedTransfers.Add(current))current.PropertyChanged+=TransferChanged;
  RefreshDownloadBadge();
 }
 void TransferChanged(object? sender,PropertyChangedEventArgs e){if(e.PropertyName is nameof(Transfer.Status) or nameof(Transfer.Removed))RefreshDownloadBadge();}
 void RefreshDownloadBadge()
 {
  if(windowClosing)return;if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(new Action(RefreshDownloadBadge));return;}
  var count=transfers.Count(t=>t.IsDownload&&!t.Removed&&(t.Status is "等待中" or "进行中"));DownloadBadgeText.Text=count>99?"99+":count.ToString();DownloadBadge.Visibility=count==0?Visibility.Collapsed:Visibility.Visible;NavTasks.ToolTip=count==0?"查看下载记录":"等待或下载中的任务："+count;
 }
 async void DownloadNotice(string name,string state)
 {
  if(windowClosing)return;int revision=++noticeRevision;DownloadToast.BeginAnimation(OpacityProperty,null);DownloadToast.Opacity=1;DownloadToastText.Text=name+" · "+state;
  bool failed=state=="下载失败";DownloadToast.Background=Brush(failed?"#3B2930":"#20352F");DownloadToast.BorderBrush=Brush(failed?"#81505E":"#3A5F52");DownloadToastText.Foreground=Brush(failed?"#FFC0C2":"#B8F2D9");DownloadToastIcon.Foreground=DownloadToastText.Foreground;DownloadToastIcon.Text=failed?"!":state=="下载完成"?"✓":state=="已取消"?"–":"↓";
  if(!settings.Animations||!SystemParameters.ClientAreaAnimation){await Task.Delay(2000);if(revision==noticeRevision&&!windowClosing)DownloadToast.Opacity=0;return;}
  var animation=new DoubleAnimationUsingKeyFrames{Duration=TimeSpan.FromSeconds(2)};animation.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.Zero)));animation.KeyFrames.Add(new EasingDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(120))));animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(1,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(900))));animation.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromSeconds(2)),new CubicEase{EasingMode=EasingMode.EaseIn}));
  animation.Completed+=(_,_)=>{if(revision!=noticeRevision||windowClosing)return;DownloadToast.BeginAnimation(OpacityProperty,null);DownloadToast.Opacity=0;};DownloadToast.BeginAnimation(OpacityProperty,animation);
 }
 void StopDownloadFeedback(){noticeRevision++;DownloadToast.BeginAnimation(OpacityProperty,null);transfers.CollectionChanged-=TransfersChanged;foreach(var item in observedTransfers)item.PropertyChanged-=TransferChanged;observedTransfers.Clear();}
}
