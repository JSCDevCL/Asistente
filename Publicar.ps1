# Genera la versión para repartir: publicar\JSCDevAsistente-win-x64.zip
# Para una release en GitHub: sube ese .zip a una release cuya etiqueta sea la versión del .csproj (por ejemplo v1.0.0).
Set-Location $PSScriptRoot
$version = ([xml](Get-Content AsistenteWindows.csproj)).Project.PropertyGroup.Version | Where-Object { $_ } | Select-Object -First 1

dotnet publish AsistenteWindows.csproj -c Release -o publicar\JSCDevAsistente
if ($LASTEXITCODE -ne 0) { throw "La publicación falló." }

$zip = "publicar\JSCDevAsistente-win-x64.zip"
Remove-Item $zip -ErrorAction SilentlyContinue
Compress-Archive -Path publicar\JSCDevAsistente\* -DestinationPath $zip

$hash = (Get-FileHash $zip -Algorithm SHA256).Hash
"$hash  JSCDevAsistente-win-x64.zip" | Set-Content publicar\SHA256.txt -Encoding ascii

"Listo: $zip  (versión $version, $([math]::Round((Get-Item $zip).Length / 1MB)) MB)"
"Etiqueta de la release: v$version"
"Con GitHub CLI:  gh release create v$version $zip --title v$version --notes 'Novedades de esta versión'"
"SHA-256: $hash  (guardado en publicar\SHA256.txt; pégalo en las notas de la release)"
