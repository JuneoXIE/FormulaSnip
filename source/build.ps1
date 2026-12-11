$ErrorActionPreference='Stop'
$env:DOTNET_CLI_TELEMETRY_OPTOUT='1'
$env:DOTNET_GENERATE_ASPNET_CERTIFICATE='false'
$root=$PSScriptRoot
$model=Join-Path $root 'model'
New-Item -ItemType Directory -Force -Path $model | Out-Null
$revision='1cef9f0bdcd6a4c63df7de1311fb0894593340cc'
$files=@{
 'encoder_model.onnx'='080a3f660f08bc9ebcacdd96e34be6b6400f8c7e62d7cd0dd8251badc37f610b'
 'decoder_model.onnx'='917deb98e91a0453c5f234f58a0f32f9fb037de8527c7eb4ed394daf9e692f2a'
 'tokenizer.json'='4ffbeb2143e6a38324bb6111b7a8109530d38a076a8439aa5777535f0a32758a'
}
foreach($name in $files.Keys){
 $path=Join-Path $model $name
 if(-not(Test-Path -LiteralPath $path) -or (Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $files[$name]){
  Invoke-WebRequest -Uri "https://huggingface.co/breezedeus/pix2text-mfr-1.5/resolve/$revision/$name" -OutFile $path
 }
 if((Get-FileHash -LiteralPath $path -Algorithm SHA256).Hash -ne $files[$name]){throw "Model SHA256 mismatch: $name"}
}
$build=Join-Path $root 'build'
$publish=Join-Path $build 'publish'
& dotnet publish (Join-Path $root 'FormulaSnip.csproj') -c Release -r win-x64 --self-contained true -o $publish
if($LASTEXITCODE -ne 0){throw 'Publish failed'}
Add-Type -AssemblyName System.IO.Compression.FileSystem
$payload=Join-Path $build 'payload.zip'
if(Test-Path -LiteralPath $payload){Remove-Item -LiteralPath $payload -Force}
$zip=[IO.Compression.ZipFile]::Open($payload,[IO.Compression.ZipArchiveMode]::Create)
try{
 foreach($name in $files.Keys){[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,(Join-Path $model $name),$name,[IO.Compression.CompressionLevel]::Optimal)|Out-Null}
 foreach($file in (Get-ChildItem -LiteralPath (Join-Path $root 'licenses') -File)){[IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip,$file.FullName,('licenses/'+$file.Name),[IO.Compression.CompressionLevel]::Optimal)|Out-Null}
}finally{$zip.Dispose()}
$target=Join-Path $build 'FormulaSnip.exe'
Copy-Item -LiteralPath (Join-Path $publish 'FormulaSnip.exe') -Destination $target -Force
$out=[IO.File]::Open($target,[IO.FileMode]::Append,[IO.FileAccess]::Write)
$input=[IO.File]::OpenRead($payload)
try{$input.CopyTo($out);$writer=[IO.BinaryWriter]::new($out,[Text.Encoding]::UTF8,$true);$writer.Write([long]$input.Length);$writer.Write([Text.Encoding]::ASCII.GetBytes('FSNIP001'));$writer.Flush()}finally{$input.Dispose();$out.Dispose()}
Write-Output "Built standalone executable: $target"
