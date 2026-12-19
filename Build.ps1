param([string]$Dotnet='dotnet',[string]$ISCC='ISCC.exe',[string]$Out="$PSScriptRoot\dist",[switch]$SkipPublish)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
New-Item -ItemType Directory -Force -Path $Out | Out-Null
$Out=(Resolve-Path $Out).Path
if (!$SkipPublish) {
 & $Dotnet publish .\PowerPilot.csproj -c Release -r win-x64 --self-contained true -o $Out
 if ($LASTEXITCODE -ne 0) {throw 'Publish failed'}
}
Add-Type -AssemblyName System.IO.Compression
$stream=[System.IO.File]::Open("$Out\PowerPilot.vsix",'Create')
$zip=[System.IO.Compression.ZipArchive]::new($stream,'Create')
function Write-PilotEntry($file,$text){
 $w=[System.IO.StreamWriter]::new($zip.CreateEntry($file).Open(),[System.Text.UTF8Encoding]::new($false))
 $w.Write($text)
 $w.Dispose()
}
try {
 Write-PilotEntry 'extension/package.json' (Get-Content -Raw -Encoding utf8 package.json)
 Write-PilotEntry 'extension/bridge.js' (Get-Content -Raw -Encoding utf8 bridge.js)
 Write-PilotEntry '[Content_Types].xml' '<Types xmlns="http://schemas.openxmlformats.org/package/2006/content-types"><Default Extension="json" ContentType="application/json"/><Default Extension="js" ContentType="application/javascript"/><Default Extension="vsixmanifest" ContentType="text/xml"/></Types>'
 Write-PilotEntry 'extension.vsixmanifest' '<PackageManifest Version="2.0.0" xmlns="http://schemas.microsoft.com/developer/vsx-schema/2011"><Metadata><Identity Language="en-US" Id="powerpilot-save" Version="1.0.0" Publisher="local-powerpilot"/><DisplayName>PowerPilot Save</DisplayName><Description>Save trusted local documents on PowerPilot request.</Description><Categories>Other</Categories><Properties><Property Id="Microsoft.VisualStudio.Code.Engine" Value="^1.80.0"/></Properties></Metadata><Installation><InstallationTarget Id="Microsoft.VisualStudio.Code"/></Installation><Dependencies/><Assets><Asset Type="Microsoft.VisualStudio.Code.Manifest" Path="extension/package.json" Addressable="true"/></Assets></PackageManifest>'
}finally{$zip.Dispose();$stream.Dispose()}
Copy-Item -Path Guide.html -Destination $Out
& $ISCC "/DBin=$Out" Setup.iss
if ($LASTEXITCODE -ne 0) {throw 'Installer build failed'}

