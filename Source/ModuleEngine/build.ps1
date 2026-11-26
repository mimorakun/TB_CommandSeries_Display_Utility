$ErrorActionPreference='Stop'
Push-Location -LiteralPath $PSScriptRoot
try {
 npm ci --ignore-scripts --no-audit --no-fund --cache (Join-Path $PSScriptRoot '.npm-cache')
 if ($LASTEXITCODE -ne 0) { throw 'Dependency restore failed' }
 $taskEngineCompiler=Join-Path $PSScriptRoot 'node_modules/@esbuild/win32-x64/esbuild.exe'
 $taskEngineOutput=Join-Path $PSScriptRoot '../Web/module-engine.js'
 & $taskEngineCompiler engine.mjs --bundle --platform=browser --conditions=browser --loader:.wasm=binary --target=es2020 --legal-comments=eof --minify --format=iife --global-name=DeviceDeskModuleEngine --define:import.meta.url=self.location.href ('--outfile='+$taskEngineOutput)
 if ($LASTEXITCODE -ne 0) { throw 'Engine build failed' }
 & $taskEngineCompiler engine.mjs --bundle --platform=browser --conditions=browser --loader:.wasm=binary --target=es2020 --legal-comments=eof --minify --format=esm --outfile=engine-test.mjs
 if ($LASTEXITCODE -ne 0) { throw 'Test engine build failed' }
} finally { Pop-Location }
