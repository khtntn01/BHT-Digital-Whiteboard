param(
    [string]$Version = "1.2.0",
    [string]$CommitMessage = "Release BHT Digital Whiteboard",
    [string]$RepoUrl = "https://github.com/khtntn01/BHT-Digital-Whiteboard.git"
)

$ErrorActionPreference = "Stop"

Write-Host "=== 1. Running unit tests ===" -ForegroundColor Cyan
dotnet build-server shutdown | Out-Null
dotnet test -m:1
if ($LASTEXITCODE -ne 0) { throw "Unit tests failed!" }

Write-Host "=== 2. Building Portable & Setup EXE in dist/ ===" -ForegroundColor Cyan
Get-Process -Name "BHTDigitalWhiteboard", "BHT_Digital_Whiteboard_Setup" -ErrorAction SilentlyContinue | Stop-Process -Force
Remove-Item -Recurse -Force "dist\BHT_Digital_Whiteboard_Portable", "installer\out", "installer\stage", "src\BHT.Whiteboard\obj" -ErrorAction SilentlyContinue
Remove-Item -Force "dist\BHT_Digital_Whiteboard_Portable.zip", "dist\BHT_Digital_Whiteboard_Setup.exe", "installer\payload.zip" -ErrorAction SilentlyContinue
New-Item -ItemType Directory -Force -Path "dist\BHT_Digital_Whiteboard_Portable\samples" | Out-Null

dotnet publish "src\BHT.Whiteboard\BHT.Whiteboard.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=None -p:DebugSymbols=false -o "dist\BHT_Digital_Whiteboard_Portable"
if ($LASTEXITCODE -ne 0) { throw "Portable publish failed!" }

dotnet build-server shutdown | Out-Null
Copy-Item -Path "samples\*" -Destination "dist\BHT_Digital_Whiteboard_Portable\samples" -Force
Get-ChildItem -Path "dist\BHT_Digital_Whiteboard_Portable" -Filter "*.pdb" -Recurse | Remove-Item -Force

$exe = (Resolve-Path "dist\BHT_Digital_Whiteboard_Portable\BHTDigitalWhiteboard.exe").Path
for ($i = 0; $i -lt 15; $i++) {
    try {
        $fs = [System.IO.File]::Open($exe, [System.IO.FileMode]::Open, [System.IO.FileAccess]::Read, [System.IO.FileShare]::Read)
        $fs.Close()
        break
    } catch { Start-Sleep -Seconds 1 }
}

Add-Type -AssemblyName System.IO.Compression.FileSystem
[System.IO.Compression.ZipFile]::CreateFromDirectory((Resolve-Path "dist\BHT_Digital_Whiteboard_Portable").Path, (Join-Path (Get-Location) "dist\BHT_Digital_Whiteboard_Portable.zip"))
Copy-Item -Path "dist\BHT_Digital_Whiteboard_Portable.zip" -Destination "installer\payload.zip" -Force

dotnet publish "installer\BHT.Installer\BHT.Installer.csproj" -c Release -r win-x64 --self-contained true -p:EnableCompressionInSingleFile=true -p:DebugType=None -p:DebugSymbols=false -o "installer\out"
if ($LASTEXITCODE -ne 0) { throw "Setup publish failed!" }

dotnet build-server shutdown | Out-Null
Copy-Item -Path "installer\out\BHT_Digital_Whiteboard_Setup.exe" -Destination "dist\BHT_Digital_Whiteboard_Setup.exe" -Force
Remove-Item -Recurse -Force "installer\out" -ErrorAction SilentlyContinue
Remove-Item -Force "installer\payload.zip" -ErrorAction SilentlyContinue

Write-Host "=== 3. Git Commit, Tag & Push to GitHub ===" -ForegroundColor Cyan
$remote = git remote get-url origin 2>$null
if (-not $remote) {
    git remote add origin $RepoUrl
} elseif ($remote -ne $RepoUrl) {
    git remote set-url origin $RepoUrl
}

git add -A
git commit -m "$CommitMessage (v$Version)" 2>$null
$tag = "v$Version"
git tag -f $tag
git push origin main
git push -f origin $tag

if (Get-Command gh -ErrorAction SilentlyContinue) {
    Write-Host "=== 4. Uploading Release Assets via GitHub CLI ===" -ForegroundColor Cyan
    gh release create $tag "dist\BHT_Digital_Whiteboard_Setup.exe" "dist\BHT_Digital_Whiteboard_Portable.zip" --title "BHT Digital Whiteboard $tag" --notes "$CommitMessage"
} else {
    Write-Host "Da day branch main va tag $tag len $RepoUrl. GitHub Actions (.github/workflows/release.yml) se tu dong tao ban Release kem file Setup & Portable!" -ForegroundColor Green
}
