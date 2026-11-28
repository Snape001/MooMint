$projectRoot = Split-Path -Parent $PSScriptRoot
$ErrorActionPreference='Stop'
Add-Type -AssemblyName PresentationCore,PresentationFramework,WindowsBase,System.Xaml
$xaml = @"
<Canvas xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" xmlns:x="http://schemas.microsoft.com/winfx/2006/xaml" Width="246" Height="471" ClipToBounds="True">
  <Canvas.Background><LinearGradientBrush StartPoint="0,0" EndPoint=".85,1"><GradientStop Color="#163B2D"/><GradientStop Color="#355843" Offset="1"/></LinearGradientBrush></Canvas.Background>
  <TextBlock Canvas.Left="22" Canvas.Top="29" FontFamily="Georgia" FontStyle="Italic" FontSize="32" FontWeight="Bold" Foreground="#F5F5DD" Text="MooMint"/>
  <Rectangle Canvas.Top="83" Canvas.Left="23" Width="31" Height="2" Fill="#B7D79A"/>
  <Ellipse Canvas.Left="-25" Canvas.Top="131" Width="295" Height="295" Stroke="#355843" StrokeThickness="1"/>
  <Ellipse Canvas.Left="-5" Canvas.Top="151" Width="255" Height="255">
    <Ellipse.Fill><LinearGradientBrush StartPoint="0,0" EndPoint=".3,1"><GradientStop Color="#6A8665"/><GradientStop Color="#395D47" Offset=".95"/></LinearGradientBrush></Ellipse.Fill>
  </Ellipse>
  <Ellipse Canvas.Left="39" Canvas.Top="369" Width="162" Height="13"><Ellipse.Fill><RadialGradientBrush><GradientStop Color="#77223E2D"/><GradientStop Color="#00223E2D" Offset="1"/></RadialGradientBrush></Ellipse.Fill></Ellipse>
  <Image x:Name="Calf" Width="265" Height="265" Canvas.Left="-10" Canvas.Top="132" RenderOptions.BitmapScalingMode="HighQuality"/>
  <Path Fill="#CEE1AB" Canvas.Left="211" Canvas.Top="135" Data="M5,0 Q5,4 10,5 Q5,5.5 5,10 Q4.5,5.5 0,5 Q4.5,4 5,0Z"/>
  <TextBlock Canvas.Left="23" Canvas.Top="426" FontFamily="Microsoft YaHei UI" FontSize="13.5" Foreground="#DFEACF" x:Name="Motto"/>
</Canvas>
"@
$root=[Windows.Markup.XamlReader]::Parse($xaml)
$dashboard = [xml][IO.File]::ReadAllText((Join-Path $projectRoot 'src\Dashboard.xaml'))
$ns = [Xml.XmlNamespaceManager]::new($dashboard.NameTable)
$ns.AddNamespace('x', 'http://schemas.microsoft.com/winfx/2006/xaml')
$motto = $dashboard.SelectSingleNode('//*[@x:Name="Motto"]', $ns)
if (!$motto -or !$motto.GetAttribute('Text')) { throw 'Dashboard motto missing.' }
$root.FindName('Motto').Text = $motto.GetAttribute('Text')
$im=[Windows.Media.Imaging.BitmapImage]::new([uri]::new([IO.Path]::Combine($projectRoot,'assets','mint-calf.png')))
$root.FindName('Calf').Source=$im
$root.Measure([Windows.Size]::new(246,471))
$root.Arrange([Windows.Rect]::new(0,0,246,471))
$root.UpdateLayout()
$bmp=[Windows.Media.Imaging.RenderTargetBitmap]::new(738,1413,288,288,[Windows.Media.PixelFormats]::Pbgra32)
$bmp.Render($root)
$encoder=[Windows.Media.Imaging.PngBitmapEncoder]::new()
$encoder.Frames.Add([Windows.Media.Imaging.BitmapFrame]::Create($bmp))
$file=[IO.File]::Create([IO.Path]::Combine($projectRoot,'installer','cover.png'))
try { $encoder.Save($file) } finally { $file.Dispose() }