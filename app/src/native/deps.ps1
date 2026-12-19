# Pinned .NET Framework and native x64 assemblies, staged only from verified archives.
param([Parameter(Mandatory=$true)][string]$Destination)
$ErrorActionPreference='Stop'
$deps=@(
    @('sharpdx.direct3d11','4.2.0','lib/net45','21DEDCF8B1DDB50EA3FF81F61D45511AEC79D727D15BDA9AE45C05D5058EE219'),
    @('sharpdx.dxgi','4.2.0','lib/net45','CB4A31BD0137EC8845B234621A690E5AB2B45830BDE0A3D27CAABC5BCED5FC97'),
    @('sharpdx','4.2.0','lib/net45','117126040200FAAA118F1312AD5A5B1E7D067C90ABF6E726F18B6D1635216FC3'),
    @('skiasharp.nativeassets.win32','2.88.9','runtimes/win-x64/native','90FE573391A0C0719F3497DEE13DB23B934866D885EF50DDA74A5DD6F1B957FE'),
    @('skiasharp','2.88.9','lib/net462','8D9FF89D55D826DAF3F5205FEAC61CFECD05C52ED178860CE24324AE1652FB6E'),
    @('system.buffers','4.5.1','lib/net461','C30B3DD2C7E2F4CEE4B823D692FD42118309B42AB1F5007F923D329A5B0D6B12'),
    @('system.memory','4.5.5','lib/net461','10F43DA352A29FB2B3188E4EDD4DCF5100194C8B526E4F61FE2E2B5623775A22'),
    @('system.numerics.vectors','4.5.0','lib/net46','A9D49320581FDA1B4F4BE6212C68C01A22CDF228026099C20A8EABEFCF90F9CF'),
    @('system.runtime.compilerservices.unsafe','4.5.3','lib/net461','96764C52A44EE1161151E48EF07489F72047A851CB55B99E9F01D6908536D1A9')
)
Add-Type -AssemblyName System.IO.Compression.FileSystem
$cache='build/native'
New-Item -ItemType Directory -Path $cache -Force | Out-Null
Copy-Item -LiteralPath "$PSScriptRoot/SharpDX-LICENSE.txt" -Destination $Destination
foreach($pkg in $deps) {
    $id,$version,$folder,$sha=$pkg
    $file="$cache/$id.zip"
    if(!(Test-Path $file) -or (Get-FileHash $file).Hash -ne $sha) {
        Invoke-WebRequest -Uri "https://api.nuget.org/v3-flatcontainer/$id/$version/$id.$version.nupkg" -OutFile $file -UseBasicParsing
        if((Get-FileHash $file).Hash -ne $sha){ throw "Package checksum mismatch for $id" }
    }
    $archive=[IO.Compression.ZipFile]::OpenRead((Resolve-Path $file).Path)
    try {
        foreach($entry in $archive.Entries) {
            if($entry.FullName -like "$folder/*.dll") {
                $target=$entry.Name
            } elseif ($entry.FullName -in 'LICENSE.txt','THIRD-PARTY-NOTICES.txt' -and $id -ne 'skiasharp.nativeassets.win32') {
                $target="$id-$($entry.Name)"
            } else {continue}
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,"$PWD/$Destination/$target",$true)
        }
    } finally { $archive.Dispose() }
}
