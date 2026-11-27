# Wusool database snapshot

The encrypted file contains the complete SQL Server backup of `Wusool_Dev` from November 28, 2026. The separate key is held by the project owner. Store it outside the repository.

Use PowerShell 7.4 or later to decrypt to a private location that the target SQL Server service can read.

```powershell
pwsh -File ./database/Unlock-WusoolBackup.ps1 -InputPath ./database/Wusool_Dev-20261128.bak.aes -KeyFile <local-key-file> -OutputPath <private-output-path>
```

Restore the resulting `.bak` using SQL Server Management Studio on SQL Server 2025 (17.x) or later. Choose a new database name to avoid replacing an existing database. Configure the app with `ConnectionStrings__Wusool` if you use a different server or name. The backup includes database rows and database-level objects. SQL Server instance-level logins and ASP.NET Data Protection keys are configured on the destination host separately.

Open `Wusool.Migration/Wusool.slnx` with the .NET 10 SDK and start `Wusool.Web`.

The uploaded source uses the free map embed by default. A deployment that needs Google Maps JavaScript can configure its own domain-restricted browser key in `wwwroot/assets/api-config.js`.
