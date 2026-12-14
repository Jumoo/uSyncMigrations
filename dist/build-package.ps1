<#
SYNOPSIS
    Buils the optionally pushes the uSync packages.
#>
param (

    [Parameter(Mandatory)]
    [string]
    [Alias("v")]  $version, #version to build

    [Parameter()]
    [string]
    $suffix, # optional suffix to append to version (for pre-releases)

    [Parameter()]
    [string]
    $env = 'release', #build environment to use when packing

    [Parameter()]
    [switch]
    $push = $false #push to devops nightly feed
)

if ($version.IndexOf('-') -ne -1) {
    Write-Host "Version shouldn't contain a - (remember version and suffix are seperate)"
    exit
}

$fullVersion = $version;

if (![string]::IsNullOrWhiteSpace($suffix)) {
    $fullVersion = -join ($version, '-', $suffix)
}

$majorFolder = $version.Substring(0, $version.LastIndexOf('.'))

$outFolder = ".\$majorFolder\$version\$fullVersion"
if (![string]::IsNullOrWhiteSpace($suffix)) {
    $suffixFolder = $suffix;
    if ($suffix.IndexOf('.') -ne -1) {
        $suffixFolder = $suffix.substring(0, $suffix.indexOf('.'))
    }
    $outFolder = ".\$majorFolder\$version\$version-$suffixFolder\$fullVersion"
}

"----------------------------------"
Write-Host "Version  :" $fullVersion
Write-Host "Config   :" $env
Write-Host "Folder   :" $outFolder
"----------------------------------"; ""

$buildParams = "ContinuousIntegrationBuild=true,version=$fullVersion"

dotnet build ..\src\uSync.Migrations.Engine\uSync.Migrations.Engine.csproj -c $env
dotnet build ..\src\uSync.Migrations.Core\uSync.Migrations.Core.csproj -c $env
dotnet build ..\src\uSync.Migrations.Client\uSync.Migrations.Client.csproj -c $env
dotnet build ..\src\uSync.Migrations.Migrators\uSync.Migrations.Migrators.csproj -c $env
dotnet build ..\src\uSync.Migrations\uSync.Migrations.csproj -c $env

""; "##### Packaging"; "----------------------------------" ; ""

dotnet pack ..\src\uSync.Migrations.Engine\uSync.Migrations.Engine.csproj -c $env -o $outFolder /p:$buildParams
dotnet pack ..\src\uSync.Migrations.Core\uSync.Migrations.Core.csproj -c $env -o $outFolder /p:$buildParams
dotnet pack ..\src\uSync.Migrations.Client\uSync.Migrations.Client.csproj -c $env -o $outFolder /p:$buildParams
dotnet pack ..\src\uSync.Migrations.Migrators\uSync.Migrations.Migrators.csproj -c $env -o $outFolder /p:$buildParams
dotnet pack ..\src\uSync.Migrations\uSync.Migrations.csproj -c $env -o $outFolder /p:$buildParams

""; "##### Copying to LocalGit folder"; "----------------------------------" ; ""
XCOPY "$outFolder\*.nupkg" "C:\Source\localgit" /Q /Y 

if ($push) {
    ""; "##### Pushing to our nighly package feed"; "----------------------------------" ; ""
    &nuget.exe push "$outFolder\*.nupkg" -ApiKey AzureDevOps -src https://pkgs.dev.azure.com/jumoo/Public/_packaging/nightly/nuget/v3/index.json
}

Write-Host "uSync.Migrations Packaged : $fullVersion"