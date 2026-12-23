
partial class RareCut {
 const string UiFont="Helvetica Neue, Helvetica, Arial";
 const string QualityLayout=@"<ContextMenu xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' FontFamily='"+UiFont+@"' FontSize='13'
 Placement='Top' VerticalOffset='-6' HasDropShadow='False'>
  <ContextMenu.Template>
   <ControlTemplate TargetType='ContextMenu'>
    <Border Background='White' CornerRadius='16' Padding='10,10,10,12' Width='246' Margin='8,8,8,12'>
     <Border.Effect><DropShadowEffect BlurRadius='14' ShadowDepth='4' Opacity='.42'/></Border.Effect>
     <StackPanel>
      <TextBlock Foreground='Black' FontSize='14' FontWeight='Bold' Margin='5,2,0,8'>Export quality</TextBlock>
      <ItemsPresenter/>
     </StackPanel>
    </Border>
   </ControlTemplate>
  </ContextMenu.Template>
  <ContextMenu.ItemContainerStyle>
   <Style TargetType='MenuItem'>
    <Setter Property='Template'>
     <Setter.Value>
      <ControlTemplate TargetType='MenuItem'>
       <Border x:Name='Row' CornerRadius='11' Background='#F4F4F4' Padding='11,0' Height='34' Margin='0,2' Cursor='Hand'>
        <Grid VerticalAlignment='Center'>
         <Grid.ColumnDefinitions><ColumnDefinition Width='*'/><ColumnDefinition Width='Auto'/><ColumnDefinition Width='24'/></Grid.ColumnDefinitions>
         <TextBlock x:Name='Label' Text='{TemplateBinding Header}' Foreground='Black' FontWeight='Bold'/>
         <TextBlock x:Name='SizeLabel' Grid.Column='1' Text='{TemplateBinding Tag}' Foreground='#555555'/>
         <Path x:Name='Tick' Grid.Column='2' Visibility='Hidden' HorizontalAlignment='Right' VerticalAlignment='Center'
          Stroke='White' StrokeThickness='2' StrokeLineJoin='Round' Data='M0,5 L4,9 12,1'/>
        </Grid>
       </Border>
       <ControlTemplate.Triggers>
        <Trigger Property='IsHighlighted' Value='True'><Setter TargetName='Row' Property='Background' Value='#DFDFDF'/></Trigger>
        <Trigger Property='IsChecked' Value='True'>
         <Setter TargetName='Row' Property='Background' Value='Black'/>
         <Setter TargetName='Label' Property='Foreground' Value='White'/>
         <Setter TargetName='SizeLabel' Property='Foreground' Value='#E6E6E6'/>
         <Setter TargetName='Tick' Property='Visibility' Value='Visible'/>
        </Trigger>
       </ControlTemplate.Triggers>
      </ControlTemplate>
     </Setter.Value>
    </Setter>
   </Style>
  </ContextMenu.ItemContainerStyle>
 </ContextMenu>";

 const string Layout=@"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' Title='Rare Cutter' Width='970' Height='720' MinWidth='760' MinHeight='500' Background='Black' Foreground='White' FontFamily='"+UiFont+@"' UseLayoutRounding='True' SnapsToDevicePixels='True' WindowStartupLocation='CenterScreen'>
 <Window.Resources>
  <Style TargetType='Button'>
   <Setter Property='Cursor' Value='Hand'/>
   <Setter Property='Margin' Value='0,0,8,0'/>
   <Setter Property='Padding' Value='14,0'/>
   <Setter Property='Height' Value='31'/>
   <Setter Property='FontSize' Value='13'/>
   <Setter Property='Background' Value='#151515'/>
   <Setter Property='Foreground' Value='White'/>
   <Setter Property='FontWeight' Value='Bold'/>
   <Setter Property='Template'><Setter.Value>
    <ControlTemplate TargetType='Button'>
     <Border CornerRadius='16' Background='{TemplateBinding Background}' BorderBrush='#2A2A2A' BorderThickness='1' Padding='{TemplateBinding Padding}'>
      <ContentPresenter VerticalAlignment='Center' HorizontalAlignment='Center'/>
     </Border>
     <ControlTemplate.Triggers>
      <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.35'/><Setter Property='Cursor' Value='Arrow'/></Trigger>
     </ControlTemplate.Triggers>
    </ControlTemplate>
   </Setter.Value></Setter>
  </Style>
  <Style x:Key='CaptionButton' TargetType='Button'>
   <Setter Property='Width' Value='46'/>
   <Setter Property='Height' Value='60'/>
   <Setter Property='VerticalAlignment' Value='Top'/>
   <Setter Property='Margin' Value='0,1,0,0'/>
   <Setter Property='Cursor' Value='Arrow'/>
   <Setter Property='FontFamily' Value='Segoe MDL2 Assets'/>
   <Setter Property='FontSize' Value='10'/>
   <Setter Property='Foreground' Value='White'/>
   <Setter Property='Template'><Setter.Value>
    <ControlTemplate TargetType='Button'>
     <Border x:Name='HitArea' Background='Transparent'>
      <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
     </Border>
     <ControlTemplate.Triggers>
      <Trigger Property='IsMouseOver' Value='True'><Setter TargetName='HitArea' Property='Background' Value='#191919'/></Trigger>
      <Trigger Property='IsPressed' Value='True'><Setter TargetName='HitArea' Property='Background' Value='#252525'/></Trigger>
      <MultiTrigger>
       <MultiTrigger.Conditions><Condition Property='IsMouseOver' Value='True'/><Condition Property='Tag' Value='Close'/></MultiTrigger.Conditions>
       <Setter TargetName='HitArea' Property='Background' Value='#C42B1C'/>
      </MultiTrigger>
      <MultiTrigger>
       <MultiTrigger.Conditions><Condition Property='IsPressed' Value='True'/><Condition Property='Tag' Value='Close'/></MultiTrigger.Conditions>
       <Setter TargetName='HitArea' Property='Background' Value='#9F2218'/>
      </MultiTrigger>
     </ControlTemplate.Triggers>
    </ControlTemplate>
   </Setter.Value></Setter>
  </Style>
 </Window.Resources>
 <Border x:Name='WindowFrame' CornerRadius='8' BorderBrush='#292929' BorderThickness='1' Background='Black'>
 <Grid Margin='21,0,21,19'><Grid.RowDefinitions><RowDefinition Height='71'/><RowDefinition Height='*'/><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/></Grid.RowDefinitions>
 <DockPanel Margin='0,0,-21,0'>
  <StackPanel x:Name='WindowTools' DockPanel.Dock='Right' Orientation='Horizontal'>
   <StackPanel x:Name='Actions' Orientation='Horizontal' Margin='0,0,4,0' VerticalAlignment='Center'>
   <Button x:Name='Explorer'/>
   <Button x:Name='Replay' ToolTip='NVIDIA Replay · Settings → Video capture' Content='NVIDIA Replay'/>
   <Button x:Name='Open' Content='Open clip' Visibility='Collapsed'/>
   </StackPanel>
   <Button x:Name='Minimize' Style='{StaticResource CaptionButton}' Content='&#xE921;' ToolTip='Minimize' AutomationProperties.Name='Minimize'/>
   <Button x:Name='Maximize' Style='{StaticResource CaptionButton}' Content='&#xE922;' ToolTip='Maximize' AutomationProperties.Name='Maximize or restore'/>
   <Button x:Name='CloseWindow' Style='{StaticResource CaptionButton}' Content='&#xE8BB;' ToolTip='Close' AutomationProperties.Name='Close' Tag='Close'/>
  </StackPanel>
  <StackPanel x:Name='Brand' Orientation='Horizontal' VerticalAlignment='Center'>
   <Ellipse Width='9' Height='9' Fill='White' Margin='0,0,9,0' VerticalAlignment='Center'>
    <Ellipse.Effect><DropShadowEffect Color='White' ShadowDepth='0' BlurRadius='12' Opacity='.65'/></Ellipse.Effect>
   </Ellipse>
   <TextBlock Text='Rare Cutter' VerticalAlignment='Center' FontWeight='Bold' FontSize='15'/>
   <ToggleButton x:Name='Info' Width='22' Height='22' Margin='20,0,0,0' Cursor='Hand'
                 ToolTip='About Rare Cutter' AutomationProperties.Name='About Rare Cutter'>
    <ToggleButton.Template>
     <ControlTemplate TargetType='ToggleButton'>
      <Border x:Name='Circle' Background='#1A1A1A' CornerRadius='11'>
       <TextBlock x:Name='Letter' Text='I' Foreground='#BDBDBD' FontSize='11' FontWeight='Bold'
                  HorizontalAlignment='Center' VerticalAlignment='Center'/>
      </Border>
      <ControlTemplate.Triggers>
       <Trigger Property='IsMouseOver' Value='True'>
        <Setter TargetName='Circle' Property='Background' Value='White'/>
        <Setter TargetName='Letter' Property='Foreground' Value='Black'/>
       </Trigger>
       <Trigger Property='IsChecked' Value='True'>
        <Setter TargetName='Circle' Property='Background' Value='White'/>
        <Setter TargetName='Letter' Property='Foreground' Value='Black'/>
       </Trigger>
      </ControlTemplate.Triggers>
     </ControlTemplate>
    </ToggleButton.Template>
   </ToggleButton>
   <Popup x:Name='InfoPanel' Placement='Bottom' PlacementTarget='{Binding ElementName=Info}'
          HorizontalOffset='-108' VerticalOffset='1' AllowsTransparency='True' StaysOpen='False'
          IsOpen='{Binding IsChecked, ElementName=Info, Mode=TwoWay}'>
    <Border x:Name='InfoCard' Background='White' CornerRadius='16' Width='270' Padding='11,12,11,18' Margin='7'
            TextElement.Foreground='Black' TextElement.FontFamily='"+UiFont+@"' TextElement.FontSize='13'>
     <Border.Effect><DropShadowEffect BlurRadius='12' ShadowDepth='3' Opacity='.4'/></Border.Effect>
     <StackPanel>
      <DockPanel Margin='3,0,3,9'>
       <TextBlock x:Name='InfoVersion' DockPanel.Dock='Right' Foreground='#888' FontSize='12.5' VerticalAlignment='Center'/>
       <TextBlock Text='Rare Cutter' FontSize='14' FontWeight='Bold'/>
      </DockPanel>
      <Border Background='#F4F4F4' CornerRadius='14' Height='39' Padding='11,0' Margin='0,0,0,10'>
       <DockPanel VerticalAlignment='Center'>
        <TextBlock DockPanel.Dock='Right' Text='Soon' FontWeight='Bold' FontSize='19'/>
        <TextBlock Text='Active users' Foreground='#666' VerticalAlignment='Center'/>
       </DockPanel>
      </Border>
      <Grid>
       <Grid.Resources>
        <Style TargetType='Button'>
         <Setter Property='Cursor' Value='Hand'/>
         <Setter Property='FontSize' Value='12'/>
         <Setter Property='FontWeight' Value='Bold'/>
         <Setter Property='Height' Value='28'/>
         <Setter Property='Template'><Setter.Value>
          <ControlTemplate TargetType='Button'>
           <Border CornerRadius='14' Background='{TemplateBinding Background}'>
            <ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/>
           </Border>
           <ControlTemplate.Triggers>
            <Trigger Property='IsMouseOver' Value='True'><Setter Property='Opacity' Value='.8'/></Trigger>
            <Trigger Property='IsPressed' Value='True'><Setter Property='Opacity' Value='.65'/></Trigger>
            <Trigger Property='IsEnabled' Value='False'><Setter Property='Opacity' Value='.45'/></Trigger>
           </ControlTemplate.Triggers>
          </ControlTemplate>
         </Setter.Value></Setter>
        </Style>
       </Grid.Resources>
       <Grid.ColumnDefinitions><ColumnDefinition Width='130'/><ColumnDefinition Width='8'/><ColumnDefinition/></Grid.ColumnDefinitions>
       <Button x:Name='CheckUpdates' Content='Check for updates' Background='Black' Foreground='White' ToolTip='Check GitHub for newer versions'/>
       <Button x:Name='Uninstall' Grid.Column='2' Content='Uninstall' Background='#EEE' Foreground='Black' ToolTip='Remove the Windows integration'/>
       <Button x:Name='CancelUpdate' Grid.Column='2' Content='Cancel' Visibility='Collapsed' Background='#EEE' Foreground='Black'/>
      </Grid>
      <TextBlock x:Name='InfoMessage' Margin='3,12,3,0' TextWrapping='Wrap' Foreground='#777' LineHeight='18'
                 Text='Video processing runs on your PC. Your clips stay on this device.'/>
     </StackPanel>
    </Border>
   </Popup>
  </StackPanel>
 </DockPanel>
 <Border x:Name='PreviewArea' Cursor='Hand' Grid.Row='1' Background='Black'>
  <Grid>
   <MediaElement x:Name='Video' Stretch='Uniform' LoadedBehavior='Manual' ScrubbingEnabled='True'/>
   <Border x:Name='VideoVeil' Opacity='0' IsHitTestVisible='False' Background='Black'/>
   <Popup x:Name='Feedback' Placement='Center' StaysOpen='True' AllowsTransparency='True'
          IsHitTestVisible='False' Focusable='False' PopupAnimation='None'>
    <Grid x:Name='PlaybackBadge' Width='48' Height='48' IsHitTestVisible='False'>
     <Path x:Name='PlayIcon' Opacity='0' Fill='White' Stroke='#65000000' StrokeThickness='1' Margin='4'
           Data='M12,8.5 Q12,5.7 14.6,7.2 L34,18.5 Q36.5,20 34,21.5 L14.6,32.8 Q12,34.3 12,31.5 Z'/>
     <Path x:Name='PauseIcon' Opacity='0' Fill='White' Stroke='#65000000' StrokeThickness='1' Margin='4'
           Data='M10,9.5 A2.8,2.8 0 0 1 15.6,9.5 V30.5 A2.8,2.8 0 0 1 10,30.5 Z M24.4,9.5 A2.8,2.8 0 0 1 30,9.5 V30.5 A2.8,2.8 0 0 1 24.4,30.5 Z'/>
    </Grid>
   </Popup>
   <Viewbox x:Name='EmptyState' HorizontalAlignment='Center' VerticalAlignment='Center' Margin='24,0' StretchDirection='DownOnly'>
    <StackPanel>
     <TextBlock x:Name='HomeTitle' FontSize='57' FontWeight='Bold' Text='Open a clip' TextAlignment='Center'/>
     <TextBlock x:Name='HomeHint' Foreground='#9A9A9A' FontSize='15' Margin='0,20,0,0' TextAlignment='Center'>Choose a video <Run Foreground='White' FontWeight='Bold'>or drop it here.</Run></TextBlock>
    </StackPanel>
   </Viewbox>
  </Grid>
 </Border>
 <StackPanel x:Name='Editor' Grid.Row='2' Margin='0,16,0,0'><DockPanel><TextBlock x:Name='Time' Typography.NumeralAlignment='Tabular' DockPanel.Dock='Right' Text='00:00.00' Foreground='#BDBDBD'/><TextBlock x:Name='NameLabel' Text='No clip loaded' TextTrimming='CharacterEllipsis' FontWeight='Bold'/></DockPanel><Canvas x:Name='Rail' Height='48' Margin='0,6' Background='Transparent' Cursor='Hand'>
  <Border Canvas.Top='14' Height='20' Width='{Binding ActualWidth, ElementName=Rail}' Background='#242424' CornerRadius='7'/>
  <Border x:Name='Selection' Canvas.Top='14' Height='20' Background='#BDBDBD'/>
  <Path x:Name='Waveform' Stroke='#88000000' StrokeThickness='1.6' StrokeStartLineCap='Round' StrokeEndLineCap='Round' IsHitTestVisible='False'/>
  <Path x:Name='Cuts' Stroke='Black' StrokeThickness='3' IsHitTestVisible='False'/>
  <Border x:Name='StartGrip' Canvas.Top='6' Width='20' Height='36' CornerRadius='7,2,2,7' Background='White' Cursor='SizeWE' ToolTip='Clip start'>
   <Border Width='3' Height='14' CornerRadius='1.5' Background='Black'/>
  </Border>
  <Border x:Name='EndGrip' Canvas.Top='6' Width='20' Height='36' CornerRadius='2,7,7,2' Background='White' Cursor='SizeWE' ToolTip='Clip end'>
   <Border Width='3' Height='14' CornerRadius='1.5' Background='Black'/>
  </Border>
  <Border x:Name='Cursor' Canvas.Top='2' Width='2' Height='44' Background='White' IsHitTestVisible='False'/>
 </Canvas>
 <DockPanel Margin='0,0,0,8'><TextBlock VerticalAlignment='Center' x:Name='Marks' Typography.NumeralAlignment='Tabular' Foreground='#BBBBBB' Margin='0'/></DockPanel><DockPanel><Button x:Name='Save' Content='Export MP4' Background='White' Foreground='Black' DockPanel.Dock='Right'/><Button x:Name='Fps' DockPanel.Dock='Right' ToolTip='Export frame rate and local AI interpolation'/><Button x:Name='Quality' DockPanel.Dock='Right' ToolTip='Export resolution and bitrate'/><StackPanel Orientation='Horizontal'><Button x:Name='Play' Width='78' Content='Play'/> <Border Background='#151515' BorderBrush='#2A2A2A' BorderThickness='1' CornerRadius='16' Height='31' Padding='0,0,9,0'>
  <StackPanel Orientation='Horizontal'>
   <Button x:Name='Mute' FontFamily='Segoe MDL2 Assets' FontSize='14' Width='29' Height='29' Margin='0,0,7,0' Padding='0' AutomationProperties.Name='Mute or unmute preview'/>
   <Slider x:Name='PreviewVolume' Minimum='0' Maximum='100' Value='50' Width='88' Height='27' Cursor='Hand'
           SmallChange='1' LargeChange='10' IsMoveToPointEnabled='True' IsSnapToTickEnabled='True' TickFrequency='1'
           ToolTip='Preview volume only' AutomationProperties.Name='Preview volume'>
    <Slider.Template>
     <ControlTemplate TargetType='Slider'>
      <Grid Background='Transparent'>
       <Track x:Name='PART_Track'>
        <Track.DecreaseRepeatButton>
         <RepeatButton Command='Slider.DecreaseLarge' Focusable='False'>
          <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>
           <Border Background='White' CornerRadius='2' Height='4'/>
          </ControlTemplate></RepeatButton.Template>
         </RepeatButton>
        </Track.DecreaseRepeatButton>
        <Track.Thumb>
         <Thumb Width='12' Focusable='False'>
          <Thumb.Template><ControlTemplate TargetType='Thumb'>
           <Grid Background='Transparent'><Ellipse Height='12' Fill='White'/></Grid>
          </ControlTemplate></Thumb.Template>
         </Thumb>
        </Track.Thumb>
        <Track.IncreaseRepeatButton>
         <RepeatButton Command='Slider.IncreaseLarge' Focusable='False'>
          <RepeatButton.Template><ControlTemplate TargetType='RepeatButton'>
           <Border Background='#565656' CornerRadius='2' Height='4'/>
          </ControlTemplate></RepeatButton.Template>
         </RepeatButton>
        </Track.IncreaseRepeatButton>
       </Track>
      </Grid>
     </ControlTemplate>
    </Slider.Template>
   </Slider>
   <TextBlock x:Name='Percent' Width='40' TextAlignment='Right' FontSize='12' Typography.NumeralAlignment='Tabular' VerticalAlignment='Center'/>
  </StackPanel>
 </Border></StackPanel></DockPanel>
 <DockPanel x:Name='ProgressRow' Visibility='Collapsed' Margin='0,10,0,0'>
  <Button DockPanel.Dock='Right' x:Name='CancelExport' Content='Cancel' Margin='10,0,8,0'/>
  <ProgressBar x:Name='Progress' Height='5' Foreground='White' Background='#303030' BorderThickness='0' Maximum='100'/>
 </DockPanel>
 </StackPanel><TextBlock Grid.Row='3' x:Name='Status' Foreground='#9A9A9A' TextWrapping='Wrap' Margin='0,12,0,0'/></Grid></Border></Window>";
}
