# 動物圖檔放在 animals(各版本共用，只上傳沒有的)，測試版放在 test，正式版放在 v<版本>
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$bin = Resolve-Path PawPointer/bin/Release/net48
$out = "$env:RUNNER_TEMP/out"; New-Item -ItemType Directory -Force $out | Out-Null
Copy-Item "$bin/PawPointer.exe" $out
$hash = (Get-FileHash "$out/PawPointer.exe" -Algorithm SHA256).Hash.ToLower()
$lines = @("build $env:BUILD", "exe $hash") + (Get-Content PawPointer/obj/animals.txt)
[IO.File]::WriteAllText("$out/manifest.txt", ($lines -join "`n") + "`n")

function Has($tag) { $PSNativeCommandUseErrorActionPreference = $false; gh release view $tag --json tagName *> $null; $LASTEXITCODE -eq 0 }

if (-not (Has 'animals')) { gh release create animals --prerelease --target $env:GITHUB_SHA --title '動物圖檔' --notes '程式會自動從這裡下載動物，不需要自己下載。' }
$have = gh release view animals --json assets --jq '.assets[].name'
Get-ChildItem "$bin/animals/*.sprites" | Where-Object { $have -notcontains $_.Name } | ForEach-Object { gh release upload animals $_.FullName }

if (-not (Has 'test')) { gh release create test --prerelease --target $env:GITHUB_SHA --title '測試版' --notes '每次修改程式都會更新，可能還有問題。一般使用請下載正式版。' }
gh release upload test "$out/PawPointer.exe" "$out/manifest.txt" --clobber
Write-Host "::notice::測試版 $env:BUILD"

if ($env:GITHUB_REF -eq 'refs/heads/main') {
  $v = 'v' + ([xml](Get-Content PawPointer/PawPointer.csproj)).SelectSingleNode('//Version').InnerText
  if (-not (Has $v)) {
    Compress-Archive -CompressionLevel NoCompression -DestinationPath "$out/PawPointer-full.zip" -Path "$out/PawPointer.exe", "$bin/animals"
    gh release create $v "$out/PawPointer.exe" "$out/manifest.txt" "$out/PawPointer-full.zip" --latest --target $env:GITHUB_SHA --title $v --notes-file RELEASE.md
    Write-Host "::notice::正式版 $v"
  }
}
