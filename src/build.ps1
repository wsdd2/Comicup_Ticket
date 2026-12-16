param([string]$OutDir = "$PSScriptRoot\..\bin",[string]$Packages="$PSScriptRoot\..",[switch]$Tests)
$ErrorActionPreference='Stop'
$OutDir=[IO.Path]::GetFullPath($OutDir)
$Packages=[IO.Path]::GetFullPath($Packages)
New-Item -ItemType Directory -Path $OutDir,$Packages -Force | Out-Null
Add-Type -AssemblyName System.IO.Compression.FileSystem
function Get-VerifiedPackage([string]$Id,[string]$Version,[string]$Digest){
    $file="$Id.$Version.nupkg"
    $path=Join-Path $Packages $file
    if(-not (Test-Path -LiteralPath $path)){
        Invoke-WebRequest -UseBasicParsing -Uri "https://api.nuget.org/v3-flatcontainer/$Id/$Version/$file" -OutFile $path
    }
    if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $Digest){throw "Unexpected package hash: $file"}
    $folder=Join-Path $Packages "$Id.$Version"
    if(-not (Test-Path -LiteralPath $folder)){[IO.Compression.ZipFile]::ExtractToDirectory($path,$folder)}
    return $folder
}
$wv=Get-VerifiedPackage 'microsoft.web.webview2' '1.0.4402.50' 'CE932A5FC2E49A050839434EEC3D31F8FF0B7CB8E2FFCC79CB541B256F4B1F2B'
$qr=Get-VerifiedPackage 'qrcoder' '1.7.0' 'B2CB124014C77F571458D418144109F0F44BB38F3A7220EC5EDAF02FEA336485'
$cs=Get-ChildItem -Path "$env:ProgramFiles\Microsoft Visual Studio\*\*\MSBuild\Current\Bin\Roslyn\csc.exe" -File | Sort-Object FullName -Descending | Select-Object -First 1
if(-not $cs) { throw "Requires Visual Studio 2022 or newer with .NET Desktop Build Tools" }
$ref=[Environment]::GetFolderPath('ProgramFilesX86')+'\Reference Assemblies\Microsoft\Framework\.NETFramework\v4.8'
if(-not (Test-Path -LiteralPath $ref)){throw "Requires .NET Framework 4.8 targeting pack"}
$refs=@('mscorlib','System','System.Core','System.Drawing','System.Xaml','System.Web','System.Web.Extensions','System.Xml','System.Configuration','System.Data','PresentationCore','PresentationFramework','WindowsBase','System.Net.Http') | ForEach-Object { "/reference:$ref\$_.dll" }
$libs=@("$wv\lib\net462\Microsoft.Web.WebView2.Wpf.dll","$wv\lib\net462\Microsoft.Web.WebView2.Core.dll","$qr\lib\net40\QRCoder.dll")
foreach($lib in $libs){
    Copy-Item -LiteralPath $lib -Destination $OutDir -Force
    $refs+="/reference:$lib"
}
Copy-Item -LiteralPath "$wv\runtimes\win-x64\native\WebView2Loader.dll" -Destination $OutDir -Force
$notice=Join-Path $OutDir 'Licenses'
New-Item -ItemType Directory -Path $notice -Force | Out-Null
Copy-Item -LiteralPath "$wv\LICENSE.txt","$wv\NOTICE.txt","$PSScriptRoot\QRCoder-LICENSE.txt" -Destination $notice -Force
$resources=Get-ChildItem -Path "$PSScriptRoot\*.xaml","$PSScriptRoot\*.js" | ForEach-Object { "/resource:$($_.FullName),$($_.Name)" }
$sources=Get-ChildItem -Path "$PSScriptRoot\*.cs" -Exclude 'Tests.cs' | Select-Object -ExpandProperty FullName
$flags=@('/target:winexe','/main:Cp33.App',"/out:$OutDir\CP33.exe")
if($Tests){ $sources+="$PSScriptRoot\Tests.cs";$flags=@('/target:exe','/main:Cp33.Tests','/define:TESTS',"/out:$OutDir\Tests.exe") }
if(Test-Path -LiteralPath "$PSScriptRoot\CP33.ico"){$flags+="/win32icon:$PSScriptRoot\CP33.ico"}
& $cs.FullName /nologo /noconfig /nostdlib+ /codepage:65001 /langversion:latest /platform:x64 /optimize+ /deterministic+ @flags @refs @resources @sources
if($LASTEXITCODE){throw 'Compilation failed'}
Write-Host "Built $OutDir"
