# Instala o Caderno para o usuario atual (sem precisar de administrador).
$ErrorActionPreference = 'Stop'
$dest = Join-Path $env:USERPROFILE 'Apps\Caderno'
New-Item -ItemType Directory -Force $dest | Out-Null
foreach ($f in 'Caderno.exe', 'Caderno.cs', 'compilar.ps1', 'caderno.ico') {
    Copy-Item (Join-Path $PSScriptRoot $f) $dest -Force
}
$shell = New-Object -ComObject WScript.Shell
foreach ($folder in [Environment]::GetFolderPath('Desktop'), [Environment]::GetFolderPath('Programs')) {
    $lnk = $shell.CreateShortcut((Join-Path $folder 'Caderno.lnk'))
    $lnk.TargetPath = Join-Path $dest 'Caderno.exe'
    $lnk.WorkingDirectory = $dest
    $lnk.Description = 'Caderno - notas com caneta'
    $lnk.Save()
    "Atalho criado em $folder"
}
Start-Process (Join-Path $dest 'Caderno.exe')
"Instalado em $dest"
