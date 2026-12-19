param([switch]$Test,[switch]$UiTest,[switch]$MotionTest,[switch]$PerfTest)
if ($UiTest -or $MotionTest -or $PerfTest) { $Test = $true }
$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    node .\bundle.cjs
    if ($LASTEXITCODE) { throw 'Cannot build scene' }

    $version = '1.0.4314.35'
    $hash = '90778DEB1B77E36292828B4B5833C9255C27533F40E0DDD55891AE718944EDC4'
    $archive = 'build\WebView2.zip'
    if (!(Test-Path $archive) -or (Get-FileHash $archive).Hash -ne $hash) {
        $url = "https://api.nuget.org/v3-flatcontainer/microsoft.web.webview2/$version/microsoft.web.webview2.$version.nupkg"
        Invoke-WebRequest -Uri $url -OutFile $archive -UseBasicParsing
    }
    if ((Get-FileHash $archive).Hash -ne $hash) { throw 'WebView2 checksum mismatch' }
    $sdk = 'build\WebView2'
    if (!(Test-Path "$sdk\lib\net462\Microsoft.Web.WebView2.Core.dll")) {
        Expand-Archive -Path $archive -DestinationPath $sdk -Force
    }
    $dir = if ($Test) { 'build\test' } else { 'dist\MYLG' }
    New-Item -ItemType Directory -Path $dir -Force | Out-Null
    $core = 'Microsoft.Web.WebView2.Core.dll'
    Copy-Item "$sdk\lib\net462\$core","$sdk\runtimes\win-x64\native\WebView2Loader.dll" -Destination $dir
    Copy-Item "$sdk\LICENSE.txt","$sdk\NOTICE.txt" -Destination $dir
    & .\src\native\deps.ps1 -Destination $dir

    # Package the existing portrait as a Windows icon.
    Add-Type -AssemblyName System.Drawing
    $portrait = [Drawing.Image]::FromFile((Resolve-Path '..\01-睁眼微透视\01-睁眼人物.png').Path)
    $icon = [IO.BinaryWriter]::new([IO.File]::Create("$PSScriptRoot\build\pet.ico"))
    try {
        $images = @(16,24,32,48,64,128,256)
        $offset = 6 + 16 * $images.Count
        $icon.Write([uint16]0)
        $icon.Write([uint16]1)
        $icon.Write([uint16]$images.Count)
        $parts = foreach ($n in $images) {
            $bitmap = [Drawing.Bitmap]::new($n,$n)
            $g = [Drawing.Graphics]::FromImage($bitmap)
            $g.InterpolationMode = 'HighQualityBicubic'
            $g.DrawImage($portrait,0,0,$n,$n)
            $stream = [IO.MemoryStream]::new()
            $bitmap.Save($stream,[Drawing.Imaging.ImageFormat]::Png)
            $icon.Write([byte]($n % 256))
            $icon.Write([byte]($n % 256))
            $icon.Write([uint16]0)
            $icon.Write([uint16]1)
            $icon.Write([uint16]32)
            $icon.Write([uint32]$stream.Length)
            $icon.Write([uint32]$offset)
            $offset += $stream.Length
            ,$stream.ToArray()
            $stream.Dispose()
            $g.Dispose()
            $bitmap.Dispose()
        }
        foreach ($part in $parts) { $icon.Write([byte[]]$part) }
    } finally {
        $icon.Dispose()
        $portrait.Dispose()
    }

    $compiler = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
    $flags = @('/nologo','/platform:x64','/optimize+','/codepage:65001','/win32icon:build\pet.ico',
        "/reference:$dir\$core",'/reference:System.Web.Extensions.dll','/resource:build\scene.html,scene.html',
        '/resource:build\images.bin,images.bin','/resource:src\obs.html,obs.html','src\Obs.cs',
        'build\Keys.cs','src\Pet.cs','src\Input.cs','src\Surface.cs','src\SettingsWindow.cs')
    & .\src\native\HairCompile.ps1 -Output 'build/Hair.cso'
    $flags += @('/unsafe','/resource:build\model.json,model.json','/resource:build\Hair.cso,Hair.cso','/resource:build\Compose.cso,Compose.cso','/resource:build\Layers.cso,Layers.cso')
    $flags += Get-ChildItem src\native\*.cs | ForEach-Object { $_.FullName }
    foreach($dll in 'SkiaSharp','System.Memory','SharpDX','SharpDX.DXGI','SharpDX.Direct3D11') {
        $flags += "/reference:$dir\$dll.dll"
    }
    if ($Test) {
        $suite = if ($UiTest) { 'tests\Settings.cs' } elseif ($MotionTest) { 'tests\Motion.cs' } elseif ($PerfTest) { 'tests\Performance.cs' } else { 'tests\Verify.cs' }
        & $compiler /define:SELFTEST /target:exe "/out:$dir\Verify.exe" @flags $suite
        if ($LASTEXITCODE) { throw 'Test compilation failed' }
        & ".\$dir\Verify.exe"
        if ($LASTEXITCODE) { throw 'Desktop tests failed' }
    } else {
        & $compiler /target:winexe "/out:$dir\MYLG.exe" @flags
        if ($LASTEXITCODE) { throw 'Compilation failed' }
        if (Test-Path '使用说明.txt') { Copy-Item '使用说明.txt' -Destination $dir }
        Compress-Archive -Path $dir -DestinationPath 'dist\MYLG-Windows-x64.zip' -Force
        Get-ChildItem "$dir\MYLG.exe",'dist\MYLG-Windows-x64.zip'
    }
} finally { Pop-Location }
