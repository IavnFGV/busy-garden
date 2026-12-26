# Shown by InstallWindow while the program is closed and its files are being replaced. It opens nothing from the folder of the program.
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName PresentationFramework, PresentationCore, WindowsBase
$folder = $env:GARDEN_INSTALL_WINDOW
$say = [IO.File]::ReadAllText("$folder\window.json") | ConvertFrom-Json

# Read into the memory at once: nothing stays on the disk and nothing is held.
function Read-Picture($name) {
    $bytes = New-Object IO.MemoryStream (, [IO.File]::ReadAllBytes("$folder\$name"))
    $picture = [Windows.Media.Imaging.BitmapFrame]::Create($bytes, 'None', 'OnLoad')
    [IO.File]::Delete("$folder\$name")
    $picture
}

function New-Image($width, $height) {
    $image = New-Object Windows.Controls.Image
    $image.Width = $width
    $image.Height = $height
    $image.Stretch = 'Fill'
    $image.HorizontalAlignment = 'Left'
    $image.VerticalAlignment = 'Top'
    $image
}

$card = New-Image $say.width $say.height
$card.Source = Read-Picture 'card.png'
$sheet = Read-Picture 'frames.png'
$script:frames = @(for ($i = 0; $i -lt $say.frames; $i++) {
    $part = New-Object Windows.Int32Rect (($i % $say.columns) * $say.pixels), ([Math]::Floor($i / $say.columns) * $say.pixels), $say.pixels, $say.pixels
    $frame = New-Object Windows.Media.Imaging.CroppedBitmap $sheet, $part
    $frame.Freeze()
    $frame
})
$script:movie = New-Image $say.side $say.side
$movie.Margin = New-Object Windows.Thickness $say.left, $say.top, 0, 0
$movie.Source = $frames[0]

$grid = New-Object Windows.Controls.Grid
[void]$grid.Children.Add($card)
[void]$grid.Children.Add($movie)
$script:window = New-Object Windows.Window
$window.Title = $say.title
$window.Icon = $frames[0]
$window.WindowStyle = 'None'
$window.ResizeMode = 'NoResize'
$window.AllowsTransparency = $true
$window.Background = [Windows.Media.Brushes]::Transparent
$window.Width = $say.width
$window.Height = $say.height
$window.ShowActivated = $false
$window.Topmost = $true
$window.Content = $grid
[Windows.Automation.AutomationProperties]::SetName($window, $say.title)
if ($null -ne $say.x) { $window.Left = $say.x; $window.Top = $say.y } else { $window.WindowStartupLocation = 'CenterScreen' }

[Console]::WriteLine('READY')
if ([Console]::ReadLine() -cne 'SHOW') { return }

$script:clock = [Diagnostics.Stopwatch]::StartNew()
$script:ending = $null
$script:odd = $null
$script:looked = 0

# The installer writes how it goes into the receipt, the opened program takes it away.
function Test-Over {
    $now = $clock.Elapsed.TotalSeconds
    if ($now -gt $say.most) { return $true }
    if (-not [IO.File]::Exists($say.receipt)) {
        if ($null -eq $script:ending) { $script:ending = $now }
        # It is starting: the two windows change places without a gap.
        $opened = Get-Process -Name $say.process -ErrorAction SilentlyContinue | Where-Object { $_.MainWindowHandle -ne 0 -and $_.Path -eq $say.exe }
        return [bool]$opened -or $now - $script:ending -gt $say.opening
    }
    try { $lines = [IO.File]::ReadAllLines($say.receipt) } catch { return $false }
    $alive = $lines.Count -eq 3 -and $lines[1] -eq 'Pending' -and (Get-Process -Id $lines[2] -ErrorAction SilentlyContinue)
    if ($alive) { $script:odd = $null; return $false }
    if ($null -eq $script:odd) { $script:odd = $now }
    return $now - $script:odd -gt $say.patience
}

$timer = New-Object Windows.Threading.DispatcherTimer 'Render'
$timer.Interval = [TimeSpan]::FromMilliseconds($(if ($say.frames -gt 1) { 1000 * $say.seconds / $say.frames } else { 250 }))
$timer.Add_Tick({
    $now = $clock.Elapsed.TotalSeconds
    if ($frames.Count -gt 1) { $movie.Source = $frames[[int][Math]::Floor($now / $say.seconds * $frames.Count) % $frames.Count] }
    if ($now - $script:looked -lt .25) { return }
    $script:looked = $now
    if (Test-Over) { $window.Close() }
})
$window.Add_ContentRendered({
    $window.Topmost = $false # Above the program that is closing, but not above a question of the installer.
    try { [Console]::WriteLine('SHOWN') } catch { }
})
$timer.Start()
[void]$window.ShowDialog()
$timer.Stop()
