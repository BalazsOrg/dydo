# Each try waits at most $Patience seconds for the next bytes, and $Pauses are the seconds before each further try.
param(
    [string]$Source = 'https://dot.net/v1',
    [int[]]$Pauses = @(5, 15, 45),
    [int]$Patience = 30
)

$ErrorActionPreference = 'Stop'

# setup-dotnet owns this isolated SDK directory. Add only the patched shared runtime;
# keep its SDK and non-versioned host files intact.
if (-not $env:DOTNET_ROOT) { throw 'Setup .NET must establish DOTNET_ROOT first.' }
if ((dotnet --version) -ne '10.0.303') { throw 'Expected .NET SDK 10.0.303 before runtime provisioning.' }

$kind = if ($IsWindows) { 'ps1' } else { 'sh' }
$address = "$Source/dotnet-install.$kind"
$installer = Join-Path $env:RUNNER_TEMP "dotnet-install.$kind"
# Microsoft's installer copies what it could unpack before it fails, and takes a folder that is there for a whole runtime.
# So what a failed try left goes before the next one.
$added = @('shared/Microsoft.NETCore.App', 'host/fxr') |
    ForEach-Object { Join-Path $env:DOTNET_ROOT $_ '10.0.16' } | Where-Object { -not (Test-Path $_) }
for ($try = 1; ; $try++) {
    $step = 'download'
    try {
        Invoke-WebRequest $address -OutFile $installer -ConnectionTimeoutSeconds $Patience -OperationTimeoutSeconds $Patience
        $step = 'install'
        if ($IsWindows) {
            & $installer -Runtime dotnet -Version 10.0.16 -InstallDir $env:DOTNET_ROOT -NoPath -SkipNonVersionedFiles
        } else {
            bash $installer --runtime dotnet --version 10.0.16 --install-dir $env:DOTNET_ROOT --no-path --skip-non-versioned-files
            if ($LASTEXITCODE -ne 0) { throw "the installer ended with exit code $LASTEXITCODE" }
        }
        break
    } catch {
        # The outer message of a lost connection only says that something went wrong; its innermost cause says what.
        $cause = $_.Exception
        while ($cause.InnerException) { $cause = $cause.InnerException }
        $reason = ($_.Exception.Message, $cause.Message | Select-Object -Unique) -join ' '
        $left = ''
        try {
            $added | Where-Object { Test-Path $_ } | Remove-Item -Recurse -Force
        } catch {
            $left = " What it left could not be removed: $($_.Exception.Message)"
        }
        if ($left -or $try -gt $Pauses.Count) {
            throw "The .NET runtime 10.0.16 did not install from $address. Try $try was the last and failed in the ${step}: $reason$left"
        }
        $pause = $Pauses[$try - 1]
        Write-Host "Try $try to install the .NET runtime from $address failed in the $step; the next one starts in $pause seconds. $reason"
        Start-Sleep -Seconds $pause
    }
}

if ((dotnet --version) -ne '10.0.303') { throw 'Runtime provisioning changed the selected SDK.' }
$runtimes = dotnet --list-runtimes
if ($LASTEXITCODE -ne 0 -or -not ($runtimes -match '^Microsoft.NETCore.App 10\.0\.16 \[')) {
    throw 'Expected Microsoft.NETCore.App 10.0.16 in the selected .NET installation.'
}
$runtimes
