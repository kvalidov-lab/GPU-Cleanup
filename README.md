# GPU Cleanup

A portable Windows x64 utility for reviewing stale GPU caches and downloaded NVIDIA Game Ready packages. English and Russian interface. It runs on demand and makes no network requests. No telemetry, installer or background service.

## Use

1. Run GPU-Cleanup.exe as a normal user. Review the scan and hover over a row for its path.
2. Pick a minimum age of 7, 30 or 90 days. The last write date cannot tell you which games still use a shader.
3. Close games and driver installers. Select only the rows you want to clean. The confirmation lists each group and the estimated size. **Deletion is permanent.** Games can stutter while shaders rebuild.
4. Check the report for skipped files. The app rescans before and after cleanup. Run with administrator privileges only if a system-wide package is inaccessible and you trust your local environment.

## Scope and limitations

- NVIDIA Game Ready downloads are paired with extracted files using the 32-character package directory name. The tool requires a matching installer name, setup.exe and Display.Driver. The two newest recognized versions and all versions registered for NVIDIA display adapters are protected. Missing version information blocks package cleanup. It never targets DriverStore, installed game folders, driver settings or the registry.
- Shader recognition is conservative. It covers NVIDIA DXCache and GLCache, AMD DxCache, GLCache and VkCache, Intel ShaderCache and Windows D3DSCache. Unknown file types remain in place. AMD and Intel matching is experimental and has been checked with synthetic files only. Shader rows are separate from driver rows.
- The report counts logical bytes. Watch for a notice when at least 2 GiB of files have changed within seven days. This measures recently modified files, not net growth. No usage history is stored.
- Locked or changed files, links, encrypted and offline entries can result in a skip. Cleanup is per file and can partially complete. Empty folders may remain. Do not run alongside an updater or on untrusted writable trees. A rescan reduces, but cannot eliminate, filesystem races.

## Build and test

On Windows x64 with .NET Framework 4.8 and Windows PowerShell, run the following from the source directory.

```powershell
.\build.ps1 -Test
```

The build uses the system C# compiler and produces bin/GPU-Cleanup.exe. Tests use synthetic fixtures inside bin and a read-only scan of known local paths. No package manager is required. The binary is unsigned.

## Русский

Запустите GPU-Cleanup.exe. Переключатель RU/EN находится справа вверху. По умолчанию приложение только проверяет диск. Выберите срок и нужные строки. Перед очисткой закройте игры и программы обновления драйверов. Удаление выполняется без корзины. Пакеты драйверов и шейдеры можно чистить отдельно. Поддержка AMD и Intel пока экспериментальная.

## License

MIT. Independent project. Vendor names identify compatible products.
