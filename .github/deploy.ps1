# Uploads a published application to MonsterASP.NET with Web Deploy.
# The password is read from the DEPLOY_PASSWORD environment variable so that it does not appear in the command.
param(
    [Parameter(Mandatory)] [string] $Source,
    [Parameter(Mandatory)] [string] $Site,
    [string] $ServiceUrl = "https://$Site.siteasp.net:8172/msdeploy.axd?site=$Site",
    [int] $Attempts = 8,
    [int] $DelaySeconds = 15
)

$ErrorActionPreference = 'Stop'

if (-not $env:DEPLOY_PASSWORD) { throw 'The DEPLOY_PASSWORD secret is not set.' }
if (-not (Test-Path "$Source/web.config")) { throw "No published application in '$Source'." }

$msdeploy = "$env:ProgramFiles\IIS\Microsoft Web Deploy V3\msdeploy.exe",
    "${env:ProgramFiles(x86)}\IIS\Microsoft Web Deploy V3\msdeploy.exe" |
    Where-Object { Test-Path $_ } | Select-Object -First 1
if (-not $msdeploy) { throw 'Web Deploy is not installed.' }

$arguments = @(
    '-verb:sync'
    "-source:contentPath='$((Resolve-Path $Source).Path)'"
    "-dest:contentPath='$Site',computerName='$ServiceUrl',userName='$Site',password='$env:DEPLOY_PASSWORD',authType='Basic',includeAcls='False'"
    # Stops the application during the upload, otherwise its files are locked.
    '-enableRule:AppOffline'
    # The application writes its logs here; they must survive a deployment.
    '-skip:objectName=dirPath,absolutePath=\\logs$'
    '-disableLink:AppPoolExtension'
    '-disableLink:ContentExtension'
    '-disableLink:CertificateExtension'
    '-retryAttempts:5'
    '-retryInterval:3000'
)

# The application may need time to stop and keeps its files locked until then, so a failed upload is repeated.
# Giving up too early would leave the site stopped.
foreach ($attempt in 1..$Attempts) {
    & $msdeploy $arguments
    if ($LASTEXITCODE -eq 0) { return }
    Write-Host "Upload attempt $attempt of $Attempts failed with exit code $LASTEXITCODE."
    if ($attempt -lt $Attempts) { Start-Sleep -Seconds $DelaySeconds }
}
throw 'Web Deploy failed. The site may be stopped: run the deployment again.'
