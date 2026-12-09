param([string]$CacheRoot,[switch]$ResolveOnly,[switch]$NoDownload)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new($false)
Set-StrictMode -Version Latest
$repoRoot=Split-Path $PSScriptRoot -Parent
$version=(Get-Content -LiteralPath (Join-Path $repoRoot 'VERSION') -Raw).Trim()
if($version -notmatch '^\d+\.\d+\.\d+$'){throw 'Invalid VERSION file.'}
$releasePage='https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/tag/v'+$version
function Open-Application([string]$executable){
    if($ResolveOnly){Write-Output $executable}else{Start-Process -FilePath $executable -ArgumentList '--gui' -WorkingDirectory (Split-Path $executable -Parent)|Out-Null}
}
$portable=Join-Path $repoRoot 'UELocalizationExtractor.exe'
$built=Join-Path $repoRoot ('release\'+$version+'\UELocalizationExtractor.exe')
if(Test-Path -LiteralPath $portable){Open-Application ([IO.Path]::GetFullPath($portable));exit 0}
if(Test-Path -LiteralPath $built){Open-Application ([IO.Path]::GetFullPath($built));exit 0}
if(-not $CacheRoot){$CacheRoot=Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'UELocalizationExtractor\releases'}
$cache=[IO.Path]::GetFullPath((Join-Path $CacheRoot $version))
$exe=Join-Path $cache 'UELocalizationExtractor.exe'
$checks=Join-Path $cache 'SHA256SUMS.txt'
function File-Sha256([string]$path){
    $stream=[IO.File]::OpenRead($path)
    $algorithm=[Security.Cryptography.SHA256]::Create()
    try{return [BitConverter]::ToString($algorithm.ComputeHash($stream)).Replace('-','').ToLowerInvariant()}
    finally{$algorithm.Dispose();$stream.Dispose()}
}
function Download-File([string]$url,[string]$path){
    $request=[Net.HttpWebRequest]::Create($url)
    $request.UserAgent='UELocalizationExtractor launcher'
    $request.Timeout=120000
    $request.ReadWriteTimeout=120000
    $response=$request.GetResponse()
    try{
        $inputStream=$response.GetResponseStream()
        $outputStream=[IO.File]::Create($path)
        try{$inputStream.CopyTo($outputStream)}finally{$outputStream.Dispose();$inputStream.Dispose()}
    }finally{$response.Dispose()}
}
function Expected-Hash([string]$file,[string]$name){
    $checksumLines=@(Get-Content -LiteralPath $file | Where-Object {$_ -match ('^([0-9a-fA-F]{64})\s+\*?'+[regex]::Escape($name)+'$')})
    if($checksumLines.Count -ne 1){throw ('Invalid checksum entry: '+$name)}
    return $checksumLines[0].Substring(0,64).ToLowerInvariant()
}
function Valid-Cache {
    if((Test-Path -LiteralPath $exe) -and (Test-Path -LiteralPath $checks)){
        try{return (File-Sha256 $exe) -eq (Expected-Hash $checks 'UELocalizationExtractor.exe')}catch{return $false}
    }
    return $false
}
if(Valid-Cache){Open-Application $exe;exit 0}
if($NoDownload){throw ('Executable missing or cache checksum failed. Download the Windows runtime package from '+$releasePage)}
Write-Host 'This is a source archive. Downloading the official Windows runtime...'
Write-Host '当前为源码包，正在下载并校验官方 Windows 运行程序……'
[Net.ServicePointManager]::SecurityProtocol=[Net.SecurityProtocolType]::Tls12
New-Item -ItemType Directory -Force -Path $cache|Out-Null
$stage=Join-Path $cache ('.download-'+[guid]::NewGuid().ToString('N'))
New-Item -ItemType Directory -Path $stage|Out-Null
try{
    $name='UELocalizationExtractor-'+$version+'-win-x64.zip'
    $base='https://github.com/Brilliant-Captain/UELocalizationExtractor/releases/download/v'+$version+'/'
    $zip=Join-Path $stage $name
    $checksum=Join-Path $stage 'SHA256SUMS.txt'
    Download-File ($base+'SHA256SUMS.txt') $checksum
    Download-File ($base+$name) $zip
    if((File-Sha256 $zip) -ne (Expected-Hash $checksum $name)){throw 'Downloaded ZIP checksum mismatch.'}
    [Reflection.Assembly]::LoadWithPartialName('System.IO.Compression.FileSystem')|Out-Null
    $archive=[IO.Compression.ZipFile]::OpenRead($zip)
    try{
        $entries=@($archive.Entries | Where-Object {$_.FullName -eq 'UELocalizationExtractor.exe'})
        if($entries.Count -ne 1){throw 'Runtime executable missing or duplicated in ZIP.'}
        [IO.Compression.ZipFileExtensions]::ExtractToFile($entries[0],(Join-Path $stage 'UELocalizationExtractor.exe'),$false)
    }finally{$archive.Dispose()}
    $downloaded=Join-Path $stage 'UELocalizationExtractor.exe'
    if((File-Sha256 $downloaded) -ne (Expected-Hash $checksum 'UELocalizationExtractor.exe')){throw 'Downloaded executable checksum mismatch.'}
    Copy-Item -LiteralPath $downloaded -Destination $exe -Force
    Copy-Item -LiteralPath $checksum -Destination $checks -Force
    if(-not(Valid-Cache)){throw 'Runtime cache verification failed.'}
}catch{
    Write-Host ('下载或校验失败。请从 Releases 下载 win-x64.zip：'+$releasePage)
    Write-Host ('Download or verification failed. Open '+$releasePage)
    Write-Error $_
    exit 1
}finally{
    $resolved=[IO.Path]::GetFullPath($stage)
    if($resolved.StartsWith($cache+[IO.Path]::DirectorySeparatorChar,[StringComparison]::OrdinalIgnoreCase) -and (Test-Path -LiteralPath $resolved)){
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}
Open-Application $exe

