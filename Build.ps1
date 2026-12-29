#Requires -Version 7.2
param([Parameter(Mandatory)][string]$SettingsExe)
$ErrorActionPreference='Stop'
$SettingsExe=(Resolve-Path $SettingsExe).Path
if((Get-FileHash $SettingsExe).Hash -ne 'D5F144E720CA956651B6D847A13585EA6FBC3FB4457E1412BB8EF01C3ABE50E7'){throw 'Expected the original x64 muelle-settings.exe from Muelle 0.1.40'}
$rd=$PSScriptRoot
$kit="$rd\Source\Kit";$mu="$rd\Source\Muelle"
$out=Join-Path (Split-Path $rd -Parent) ("RinDesk-Release-"+(Get-Date -Format yyyyMMddHHmmss))
$payload="$out\Payload"
New-Item -ItemType Directory "$payload\Apps\Stage","$payload\Apps\Muelle","$payload\Apps\Keys"|Out-Null
Copy-Item $SettingsExe "$payload\Apps\Muelle\muelle-settings.exe"
Copy-Item "$rd\Defaults","$rd\Cursors","$rd\Licenses" $payload -Recurse
Copy-Item "$rd\THIRD_PARTY_NOTICES.md","$rd\LICENSE","$kit\使用说明.txt" $payload
$ErrorActionPreference='Stop';Set-Location "$rd\Source\Stage"
go build -mod=readonly -trimpath -buildvcs=false -ldflags "-s -w -H=windowsgui" -o "$payload\Apps\Stage\StageManagerForWindows.exe" .
if($LASTEXITCODE){throw "stage build"}
Copy-Item resources\icon.png "$payload\Apps\Stage\icon.png" -Force
Set-Location "$mu\apps\dock\DesktopTools"
dotnet publish DesktopTools.csproj -c Release -r win-x64 --self-contained true -o "$payload\Apps\Muelle\DesktopTools" -p:DebugType=None -p:DebugSymbols=false -p:NuGetAudit=false --ignore-failed-sources *> "$out\desktop.log"
if($LASTEXITCODE){Get-Content "$out\desktop.log" -Tail 10;throw 'DesktopTools build'}
Copy-Item "$rd\Source\Pressure\*.py" "$payload\Apps\Muelle\DesktopTools"
Get-Content "$out\desktop.log" -Tail 3
$ErrorActionPreference='Stop'
Set-Location $kit
$fx="$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$compiler=Get-ChildItem "$env:ProgramFiles\dotnet\sdk\10.*\Roslyn\bincore\csc.dll"|Sort-Object LastWriteTime -Descending|Select-Object -First 1 -ExpandProperty FullName
if(!$compiler){throw 'Install .NET 10 SDK'}
$refs=@('mscorlib','System','System.Core','System.Drawing','System.Windows.Forms','System.Web.Extensions','System.Web','System.Xml','System.Xaml','System.IO.Compression','System.IO.Compression.FileSystem','Microsoft.CSharp','WPF\WindowsBase','WPF\PresentationCore','WPF\PresentationFramework','WPF\UIAutomationTypes','WPF\UIAutomationProvider')|ForEach-Object {"/r:$fx\$_.dll"}
$common=@('/nologo','/nostdlib+','/target:winexe','/optimize+','/platform:x64','/deterministic+','/codepage:65001','/win32manifest:RinDesk.manifest')+$refs
$hub=@('Hub.cs','Profiles.cs','KitEngine.cs','LabCheck.cs','/resource:Hub.xaml,ui')
function Build-RinDeskComponent([string]$file,[string[]]$sources){
 dotnet $compiler @common "/out:$file" @sources
 if($LASTEXITCODE){throw "C# build failed $file"}
}
Build-RinDeskComponent "$payload\Apps\Keys\PageKeyLauncher.exe" @('PageKeyLauncher.cs')
Build-RinDeskComponent "$payload\Apps\Muelle\MemorySnapshot.exe" @('MemorySnapshot.cs')
Build-RinDeskComponent "$payload\RinDesk.exe" $hub

Set-Location $mu
$env:CARGO_TARGET_DIR="$out\target"
$env:RUSTFLAGS="--remap-path-prefix=$HOME=C:\Build"
cargo build --locked --release -p muelle
if($LASTEXITCODE){throw 'Dock build failed'}
Copy-Item "$out\target\release\muelle.exe" "$payload\Apps\Muelle"
python "$kit\PublicBuildPaths.py" "$payload\Apps\Muelle\muelle.exe"
if($LASTEXITCODE){throw 'Path verification failed'}
$ErrorActionPreference="Stop"
Set-Location $kit
python Package.py $out
if($LASTEXITCODE){throw 'packaging failed'}
$setup="$out\RinDesk-Setup.exe"
Build-RinDeskComponent $setup ($hub+@("/resource:$out\Files.zip,payload","/resource:$out\Files.txt,index"))
$lab=Start-Process $setup -ArgumentList '--lab' -WindowStyle Hidden -PassThru -Wait -RedirectStandardOutput "$out\lab.log" -RedirectStandardError "$out\lab-err.log"
Get-Content "$out\lab.log" -Tail 16
if($lab.ExitCode){Get-Content "$out\lab-err.log" -Tail 8;throw 'sandbox failed'}
(Get-FileHash $setup -Algorithm SHA256).Hash.ToLowerInvariant()+'  RinDesk-Setup.exe' |Set-Content "$out\SHA256SUMS.txt" -Encoding ascii
Get-Content "$out\SHA256SUMS.txt"

Write-Output $setup
