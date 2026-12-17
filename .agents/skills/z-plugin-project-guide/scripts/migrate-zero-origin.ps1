#requires -Version 7.0
param(
    [Parameter(Mandatory)] [string]$StoryDirectory,
    [string]$BackupDirectory,
    [switch]$Apply
)
$ErrorActionPreference = 'Stop'
$story = (Get-Item -LiteralPath $StoryDirectory).FullName
if (!(Test-Path -LiteralPath (Join-Path $story 'Core') -PathType Container)) {
    throw "Not a story: $story"
}
if ($Apply -and !$BackupDirectory) { throw 'Specify a new backup folder outside the story.' }
$source = Join-Path $PSScriptRoot '../../../../Assets/GameSample/MyScripts/Main/Scene/StoryCoordinateMigration.cs'
Add-Type -Path $source -ReferencedAssemblies ([Newtonsoft.Json.Linq.JObject].Assembly.Location) -CompilerOptions '/nowarn:1701,1702'
$utf8 = [Text.UTF8Encoding]::new($false, $true)
$changes = @(
    foreach ($folder in 'Core','Cache','Save') {
        $dir = Join-Path $story $folder
        if (!(Test-Path -LiteralPath $dir -PathType Container)) { continue }
        foreach ($file in Get-ChildItem -LiteralPath $dir -File) {
            if ($file.Name -notmatch '^([0-9]+|pf)$') { continue }
            if ($file.LinkType) { throw "Refusing linked file: $file" }
            $raw = [IO.File]::ReadAllText($file.FullName, $utf8)
            if ($file.Name -eq 'pf') {
                $data = [Newtonsoft.Json.Linq.JArray]::Parse($raw)
                if (![StoryCoordinateMigration]::UpgradeProgress($data)) { continue }
                $updated = $data.ToString([Newtonsoft.Json.Formatting]::Indented)
            } else {
                $data = [Newtonsoft.Json.Linq.JObject]::Parse($raw)
                if (![StoryCoordinateMigration]::UpgradeScene($data)) { continue }
                $updated = $data.ToString([Newtonsoft.Json.Formatting]::None)
            }
            [pscustomobject]@{ Path=$file.FullName; Relative="$folder/$($file.Name)"; Old=$raw; New=$updated }
        }
    }
)
Write-Output "$story : $($changes.Count) files to migrate: $($changes.Relative -join ', ')"
if (!$Apply -or !$changes.Count) { return }
$backup = [IO.Path]::GetFullPath($BackupDirectory)
if ((Test-Path -LiteralPath $backup) -or $backup.StartsWith($story + [IO.Path]::DirectorySeparatorChar, [StringComparison]::OrdinalIgnoreCase)) {
    throw "Backup must be a new directory outside $story"
}
foreach ($entry in $changes) {
    $dest = Join-Path $backup $entry.Relative
    $null = [IO.Directory]::CreateDirectory([IO.Path]::GetDirectoryName($dest))
    [IO.File]::Copy($entry.Path, $dest)
    if ([IO.File]::ReadAllText($dest, $utf8) -cne $entry.Old) { throw "Changed while backing up: $dest" }
}
Write-Output "Backup: $backup"
foreach ($entry in $changes) {
    if ([IO.File]::ReadAllText($entry.Path, $utf8) -cne $entry.Old) { throw "Changed while migrating: $($entry.Path)" }
    $tmp = Join-Path $backup ([guid]::NewGuid().ToString('N'))
    [IO.File]::WriteAllText($tmp, $entry.New, $utf8)
    [IO.File]::Move($tmp, $entry.Path, $true)
    if ([IO.File]::ReadAllText($entry.Path, $utf8) -cne $entry.New) { throw "Verification failed: $($entry.Path)" }
}
Write-Output 'Migration complete.'
