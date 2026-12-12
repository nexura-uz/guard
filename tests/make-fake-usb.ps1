<#
  Builds a harmless fake infected USB in a folder, or verifies it after cleaning.

    .\make-fake-usb.ps1 -Root C:\fake\E          # create
    .\make-fake-usb.ps1 -Root C:\fake\E -Verify  # check after cleaning

  Layout (mimics the shortcut virus):
    - a hidden+system container folder with a BLANK name holding the user's real files
    - Documents.lnk -> cmd.exe /c start x.vbs       (malicious, must be flagged)
    - x.vbs, autorun.inf, hidden svch0st.exe        (payloads, must be flagged)
    - Report.lnk -> Photos\a.txt                    (normal shortcut, must NOT be flagged)
  Nothing here is executed by the scanner or cleaner. All payloads are plain text.
#>
param(
    [Parameter(Mandatory = $true)][string]$Root,
    [switch]$Verify
)

$ErrorActionPreference = 'Stop'
$Root = [IO.Path]::GetFullPath($Root).TrimEnd('\')
$expected = "$Root.expected.csv"

function Sha($p) { (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash }

if (-not $Verify) {
    if (Test-Path -LiteralPath $Root) { throw "$Root already exists. Pick a new folder." }
    New-Item -ItemType Directory -Path $Root | Out-Null

    # Visible user folder (never touched by the virus in this layout).
    New-Item -ItemType Directory -Path "$Root\Photos" | Out-Null
    Set-Content -LiteralPath "$Root\Photos\a.txt" -Value 'photo placeholder'

    # Hidden container with a blank (single space) name, created through the \\?\ prefix.
    $container = "\\?\$Root\ "
    [IO.Directory]::CreateDirectory($container) | Out-Null
    [IO.File]::WriteAllText("$container\report.docx.txt", 'user report')
    [IO.File]::WriteAllText("$container\diplom.txt", 'user diploma')
    [IO.Directory]::CreateDirectory("$container\Курс") | Out-Null
    [IO.File]::WriteAllText("$container\Курс\конспект.txt", 'lecture notes')
    [IO.File]::WriteAllText("$container\Photos", 'name clash: must become "Photos (1)"')
    # a file in the container that is itself hidden and read-only (must come back visible)
    [IO.File]::WriteAllText("$container\secret.txt", 'hidden by virus')
    [IO.File]::SetAttributes("$container\secret.txt", 'Hidden, ReadOnly')
    [IO.File]::SetAttributes($container, 'Directory, Hidden, System')

    # Payloads.
    Set-Content -LiteralPath "$Root\x.vbs" -Value "' harmless test payload"
    Set-Content -LiteralPath "$Root\autorun.inf" -Value "[autorun]`r`nopen=x.vbs"
    Set-Content -LiteralPath "$Root\svch0st.exe" -Value 'not a real program'
    (Get-Item -LiteralPath "$Root\svch0st.exe").Attributes = 'Hidden'

    # Shortcuts.
    $sh = New-Object -ComObject WScript.Shell
    $bad = $sh.CreateShortcut("$Root\Documents.lnk")
    $bad.TargetPath = "$env:SystemRoot\System32\cmd.exe"
    $bad.Arguments = '/c start x.vbs'
    $bad.Save()
    $ok = $sh.CreateShortcut("$Root\Report.lnk")
    $ok.TargetPath = "$Root\Photos\a.txt"
    $ok.Save()

    # What the user must have after cleaning (path relative to the root, after the container is emptied).
    $rows = @(
        [pscustomobject]@{ Path = 'Photos\a.txt'; Hash = (Sha "$Root\Photos\a.txt") },
        [pscustomobject]@{ Path = 'Report.lnk'; Hash = (Sha "$Root\Report.lnk") },
        [pscustomobject]@{ Path = 'report.docx.txt'; Hash = (Sha "$container\report.docx.txt") },
        [pscustomobject]@{ Path = 'diplom.txt'; Hash = (Sha "$container\diplom.txt") },
        [pscustomobject]@{ Path = 'Курс\конспект.txt'; Hash = (Sha "$container\Курс\конспект.txt") },
        [pscustomobject]@{ Path = 'Photos (1)'; Hash = (Sha "$container\Photos") },
        [pscustomobject]@{ Path = 'secret.txt'; Hash = (Sha "$container\secret.txt") }
    )
    $rows | Export-Csv -LiteralPath $expected -NoTypeInformation -Encoding UTF8
    Write-Host "Fake USB created at $Root ($($rows.Count) user files expected after cleaning)."
    exit 0
}

# ---- verify ----
$fail = 0
foreach ($r in (Import-Csv -LiteralPath $expected -Encoding UTF8)) {
    $p = Join-Path $Root $r.Path
    if (-not (Test-Path -LiteralPath $p)) { Write-Host "MISSING  $($r.Path)"; $fail++; continue }
    if ((Sha $p) -ne $r.Hash) { Write-Host "HASH     $($r.Path)"; $fail++; continue }
    $a = (Get-Item -LiteralPath $p -Force).Attributes
    if ($a -band ([IO.FileAttributes]::Hidden -bor [IO.FileAttributes]::System -bor [IO.FileAttributes]::ReadOnly)) {
        Write-Host "STILL HIDDEN/RO  $($r.Path) ($a)"; $fail++
    }
}
foreach ($gone in 'x.vbs', 'autorun.inf', 'svch0st.exe', 'Documents.lnk') {
    if (Test-Path -LiteralPath "$Root\$gone") { Write-Host "PAYLOAD STILL THERE  $gone"; $fail++ }
}
if (-not (Test-Path -LiteralPath "$Root\Report.lnk")) { Write-Host 'normal shortcut was removed'; $fail++ }
if (Test-Path -LiteralPath "\\?\$Root\ ") { Write-Host 'container folder still exists'; $fail++ }
if ($fail -eq 0) { Write-Host 'VERIFY OK: all user files present, visible and identical; payloads gone; normal shortcut kept.' }
else { Write-Host "VERIFY FAILED: $fail problem(s)"; exit 1 }
