using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

partial class RareCut {
 readonly DispatcherTimer playbackTimer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(30)};
 void Pause(){playbackTimer.Stop();video.Pause();playing=false;play.Content="Play";}

 void SetupPreviewVolume(){
  var slider=Find<Slider>("PreviewVolume");
  var mute=Find<Button>("Mute");
  var percent=Find<TextBlock>("Percent");
  double previous=slider.Value;
  Action update=delegate{
   // Only the WPF player is affected. Export reads the original MediaClip.
   video.Volume=slider.Value/100.0;
   percent.Text=slider.Value.ToString("0")+" %";
   mute.ToolTip=slider.Value==0 ? "Unmute preview" : "Mute preview";
   mute.Content=slider.Value==0 ? "\uE74F" : slider.Value<34 ? "\uE993" : slider.Value<67 ? "\uE994" : "\uE995";
   if(slider.Value>0)previous=slider.Value;
  };
  slider.ValueChanged+=delegate{update();};
  mute.Click+=delegate{slider.Value=slider.Value>0 ? 0 : previous;};
  update();
 }

 void Toggle(){
  if(drag!=Drag.None)return;
  if(playing){
   Pause();
  }else{
   if(position<left||position>=right-.001){
    position=left;
    ShowFrame();
   }
   Draw();
   video.Play();
   playing=true;
   playbackTimer.Start();
   play.Content="Pause";
  }
  ShowPlaybackBadge();
 }

 void OpenPreview(string file){
  // A fresh player guarantees a new MediaOpened event even for an identical URI.
  preview.Stop();
  var parent=(Grid)video.Parent;
  double volume=video.Volume;
  video.Close();
  parent.Children.Remove(video);
  var player=new MediaElement{
   Stretch=Stretch.Uniform,LoadedBehavior=MediaState.Manual,
   UnloadedBehavior=MediaState.Close,ScrubbingEnabled=true,Volume=volume
  };
  video=player;
  parent.Children.Insert(0,player);
  player.MediaOpened+=delegate{
   if(player==video)FadeInVideo();
  };
  player.MediaEnded+=delegate{if(player==video)Pause();};
  player.MediaFailed+=delegate{
   if(player!=video)return;
   FadeInVideo();
   Pause();
   status.Text="Preview unavailable. Check the video codec installed on Windows.";
  };
  player.Source=new Uri(file);
  player.Play();
  player.Pause();
 }

 void FadeInVideo(){
  var veil=Find<Border>("VideoVeil");
  veil.BeginAnimation(UIElement.OpacityProperty,null);
  veil.Opacity=0;
  if(SystemParameters.ClientAreaAnimation){
   veil.BeginAnimation(UIElement.OpacityProperty,Ease(1,0,500,50));
  }
 }
}
