# Uploads a published application to MonsterASP.NET with Web Deploy.
# The password is read from the DEPLOY_PASSWORD environment variable so that it does not appear in the command.
param(
    [Parameter(Mandatory)] [string] $Source,
    [Parameter(Mandatory)] [string] $Site,
    [string] $ServiceUrl = "https://$Site.siteasp.net:8172/msdeploy.axd?site=$Site"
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

& $msdeploy $arguments
if ($LASTEXITCODE -ne 0) { throw "Web Deploy failed with exit code $LASTEXITCODE." }
