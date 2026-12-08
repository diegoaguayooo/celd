# Registro de verificación desde un clon limpio (DOC-01, AC-13)

Generado por `scripts/verificar-clon-limpio.sh`. Cada paso es un comando del README, con su código de salida y su salida.

| Campo | Valor |
|---|---|
| Commit probado | `683e8b3106002103870590a1b141f3c5780408c4` (pedido: `683e8b3106002103870590a1b141f3c5780408c4`) |
| Repositorio | https://github.com/diegoaguayooo/celd.git (clon anónimo, carpeta nueva) |
| Fecha (UTC) | 2026-12-07 23:53:10 |
| Quién / dónde | GitHub Actions, run 47948582800 · máquina nueva de GitHub, Linux 7.0.0-1018-aws x86_64 |
| .NET SDK | 8.0.428 |
| Node.js / npm | v20.20.2 / 10.8.2 |
| Docker | Docker version 28.0.4, build b8034c0 |
| Git | git version 2.56.1 |

## Pasos (README §4 a §8)

### Paso 1: Herramientas fijadas del repo (README §7: dotnet tool restore) (OK · código 0 · 2 s)

```text
$ cd celd  &&  dotnet tool restore
# … últimas líneas (log completo: logs/paso-01.log)
Tool 'dotnet-ef' (version '8.0.34') was restored. Available commands: dotnet-ef

Restore was successful.
```

### Paso 2: Compilar el API y las pruebas (README §7) (OK · código 0 · 11 s)

```text
$ cd celd  &&  dotnet build Celd.sln -c Release
# … últimas líneas (log completo: logs/paso-02.log)
  Determining projects to restore...
  Restored /tmp/tmp.wafqWXdd9c/celd/tests/Celd.Api.Tests/Celd.Api.Tests.csproj (in 2.02 sec).
  Restored /tmp/tmp.wafqWXdd9c/celd/server/Celd.Api/Celd.Api.csproj (in 2.02 sec).
  Celd.Api -> /tmp/tmp.wafqWXdd9c/celd/server/Celd.Api/bin/Release/net8.0/Celd.Api.dll
  Celd.Api.Tests -> /tmp/tmp.wafqWXdd9c/celd/tests/Celd.Api.Tests/bin/Release/net8.0/Celd.Api.Tests.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:10.64
```

### Paso 3: Levantar BD + API + web, sembrar y probar login (README §1, run-local) (OK · código 0 · 22 s)

```text
$ cd celd  &&  scripts/run-local.sh --smoke-test
# … últimas líneas (log completo: logs/paso-03.log)

found 0 vulnerabilities
Web OK

==> Prueba rápida: catálogo + login a través del proxy de la web
Login student1 OK (Student)
Login staff1 OK (Staff)
Catálogo OK (8 items)

==> Apagando todo

SMOKE TEST OK
```

### Paso 4: Pruebas del API: unit + integración con PostgreSQL real (README §8) (OK · código 0 · 29 s)

```text
$ cd celd  &&  dotnet test Celd.sln -c Release --no-build
# … últimas líneas (log completo: logs/paso-04.log)
Test run for /tmp/tmp.wafqWXdd9c/celd/tests/Celd.Api.Tests/bin/Release/net8.0/Celd.Api.Tests.dll (.NETCoreApp,Version=v8.0)
VSTest version 17.11.2 (x64)

Starting test execution, please wait...
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:   221, Skipped:     0, Total:   221, Duration: 26 s - Celd.Api.Tests.dll (net8.0)
```

### Paso 5: SPA: dependencias exactas (README §8) (OK · código 0 · 1 s)

```text
$ cd celd/client  &&  npm ci --no-audit --no-fund
# … últimas líneas (log completo: logs/paso-05.log)
npm warn EBADENGINE Unsupported engine {
npm warn EBADENGINE   package: 'vitest@5.1.2',
npm warn EBADENGINE   required: { node: '^22.12.0 || ^24.0.0 || >=26.0.0' },
npm warn EBADENGINE   current: { node: 'v20.20.2', npm: '10.8.2' }
npm warn EBADENGINE }

added 52 packages in 671ms
```

### Paso 6: SPA: tipos (README §8) (OK · código 0 · 2 s)

```text
$ cd celd/client  &&  npm run typecheck
# … últimas líneas (log completo: logs/paso-06.log)

> celd-client@0.1.0 typecheck
> tsc --noEmit

```

### Paso 7: SPA: pruebas unitarias (README §8) (OK · código 0 · 0 s)

```text
$ cd celd/client  &&  npm test
# … últimas líneas (log completo: logs/paso-07.log)
 RUN  v5.1.2 /tmp/tmp.wafqWXdd9c/celd/client

 ✓ src/a11yPrefs.test.ts (6 tests) 5ms
 ✓ src/api/apiClient.test.ts (13 tests) 65ms
 ✓ src/securityHeaders.test.ts (2 tests) 5ms
 ✓ src/components/Pagination.test.ts (4 tests) 6ms

 Test Files  4 passed (4)
      Tests  25 passed (25)
   Start at  23:54:21
   Duration  345ms (transform 40%, import 38%, tests 19%, worker 3%)

```

### Paso 8: SPA: build de producción (README §7) (OK · código 0 · 3 s)

```text
$ cd celd/client  &&  npm run build
# … últimas líneas (log completo: logs/paso-08.log)
> tsc --noEmit && vite build

vite v8.4.0 building client environment for production...
transforming...
✓ 40 modules transformed.
rendering chunks...
computing gzip size...
dist/index.html                   0.90 kB │ gzip:  0.49 kB
dist/assets/index-D4y3jnnF.css   35.44 kB │ gzip:  8.39 kB
dist/assets/index-Dfa0qpQ1.js   225.93 kB │ gzip: 72.85 kB

✓ built in 122ms
```

### Paso 9: E2E: dependencias y specs compilan (README §8) (OK · código 0 · 2 s)

```text
$ cd celd/e2e  &&  npm ci --no-audit --no-fund && npx tsc --noEmit -p .
# … últimas líneas (log completo: logs/paso-09.log)
npm warn EBADENGINE Unsupported engine {
npm warn EBADENGINE   package: '@axe-core/playwright@4.14.1',
npm warn EBADENGINE   required: { node: '>=22.12.0' },
npm warn EBADENGINE   current: { node: 'v20.20.2', npm: '10.8.2' }
npm warn EBADENGINE }

added 8 packages in 547ms
```

## Resultado

**Todos los pasos terminaron con código 0** en `683e8b3106002103870590a1b141f3c5780408c4`.

Lo que este registro no cubre: las E2E en navegador necesitan la app corriendo y contraseñas demo (README §8); se ejecutan en el CI y en DEP-01.
