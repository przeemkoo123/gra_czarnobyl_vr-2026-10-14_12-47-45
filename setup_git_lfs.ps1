# Uruchom ten skrypt PO zainstalowaniu Gita
# W PowerShell: .\setup_git_lfs.ps1

$projectPath = "e:\Gra VR\gra_czarnobyl_vr-2026-10-14_12-47-45"
Set-Location $projectPath

# 1. Inicjalizacja repozytorium
git init

# 2. Instalacja Git LFS (jednorazowo na tym komputerze)
git lfs install

# 3. Konfiguracja śledzenia dużych plików binarnych typowych dla Unity
git lfs track "*.png"
git lfs track "*.jpg"
git lfs track "*.jpeg"
git lfs track "*.tga"
git lfs track "*.psd"
git lfs track "*.tiff"
git lfs track "*.gif"
git lfs track "*.bmp"
git lfs track "*.exr"
git lfs track "*.hdr"

# Modele 3D
git lfs track "*.fbx"
git lfs track "*.FBX"
git lfs track "*.obj"
git lfs track "*.blend"
git lfs track "*.dae"
git lfs track "*.3ds"
git lfs track "*.max"

# Audio
git lfs track "*.wav"
git lfs track "*.mp3"
git lfs track "*.ogg"
git lfs track "*.aif"
git lfs track "*.aiff"
git lfs track "*.flac"

# Wideo / inne binaria
git lfs track "*.mp4"
git lfs track "*.mov"
git lfs track "*.avi"
git lfs track "*.cubemap"
git lfs track "*.unitypackage"
git lfs track "*.asset" # duże assety Unity
git lfs track "*.prefab"

# 4. Dodaj .gitattributes do repo (WAŻNE - musi być pierwszym commitem)
git add .gitattributes

# 5. Skonfiguruj dane użytkownika (zmień na swoje)
git config user.name "Patryk Ulfik"
git config user.email "twoj@email.com"

# 6. Pierwszy commit
git add .
git commit -m "Initial commit - Unity VR Chernobyl project"

Write-Host ""
Write-Host "✅ Git LFS skonfigurowany!" -ForegroundColor Green
Write-Host "Rozmiar repozytorium:" -ForegroundColor Cyan
git count-objects -vH
