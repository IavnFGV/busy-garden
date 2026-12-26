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
function Read-Frames($name, $count, $width, $height) {
    $sheet = Read-Picture $name
    for ($i = 0; $i -lt $count; $i++) {
        $part = New-Object Windows.Int32Rect ([Math]::Floor(($i % $say.columns) * $width)), ([Math]::Floor([Math]::Floor($i / $say.columns) * $height)), ([Math]::Floor($width)), ([Math]::Floor($height))
        $frame = New-Object Windows.Media.Imaging.CroppedBitmap $sheet, $part
        $frame.Freeze()
        $frame
    }
}

$script:frames = @(Read-Frames 'frames.png' $say.frames $say.pixels $say.pixels)
$script:ready = @(if ($say.ready) { Read-Frames 'ready.png' $say.frames $say.pixels $say.pixels })
$dots = $say.pixels / $say.side
$script:numbers = @(Read-Frames 'numbers.png' 101 ($say.labelWidth * $dots) ($say.labelHeight * $dots))
$script:movie = New-Image $say.side $say.side
$movie.Margin = New-Object Windows.Thickness $say.left, $say.top, 0, 0
$movie.Source = $frames[0]
$script:number = New-Image $say.labelWidth $say.labelHeight
$number.Margin = New-Object Windows.Thickness $say.labelLeft, $say.labelTop, 0, 0

$grid = New-Object Windows.Controls.Grid
[void]$grid.Children.Add($card)
[void]$grid.Children.Add($movie)
[void]$grid.Children.Add($number)
$script:window = New-Object Windows.Window
$window.Title = $say.title
$window.Icon = $frames[-1]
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
$script:share = $null
$script:shown = 0.0
$script:last = 0.0
$script:full = $null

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

# How much is done. The installer may be writing it just now: then the next time.
function Read-Share {
    $text = ''
    try {
        $file = New-Object IO.FileStream $say.progress, 'Open', 'Read', 'ReadWrite, Delete'
        try { $text = (New-Object IO.StreamReader $file).ReadToEnd() } finally { $file.Dispose() }
    }
    catch { return }
    $value = 0
    if (-not [int]::TryParse($text, [ref]$value) -or $value -lt 0 -or $value -gt 100 -or $value -eq $script:share) { return }
    $script:share = $value
    $number.Source = $numbers[$value]
    $window.Title = "$($say.title), $value %"
}

# The picture goes after the number softly: the news come in steps.
function Move-Picture($now) {
    $passed = [Math]::Min(.2, $now - $script:last)
    $script:last = $now
    if ($frames.Count -eq 1) { return }
    if ($null -ne $script:share) {
        $script:shown += ($script:share / 100 - $script:shown) * (1 - [Math]::Exp(-6 * $passed))
        if ($script:share -eq 100 -and $script:shown -gt .99) {
            if ($null -eq $script:full) { $script:full = $now }
            if ($ready.Count -gt 0) { $movie.Source = $ready[[int][Math]::Floor(($now - $script:full) / $say.seconds * $ready.Count) % $ready.Count]; return }
            $script:shown = 1
        }
    }
    elseif ($now -gt $say.silent) {
        $way = (($now - $say.silent) / $say.seconds) % 2
        $script:shown = if ($way -gt 1) { 2 - $way } else { $way }
    }
    $movie.Source = $frames[[int][Math]::Round($script:shown * ($frames.Count - 1))]
}

$timer = New-Object Windows.Threading.DispatcherTimer 'Render'
$timer.Interval = [TimeSpan]::FromMilliseconds($(if ($say.frames -gt 1) { 1000 * $say.seconds / $say.frames } else { 100 }))
$timer.Add_Tick({
    $now = $clock.Elapsed.TotalSeconds
    Move-Picture $now
    Read-Share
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
