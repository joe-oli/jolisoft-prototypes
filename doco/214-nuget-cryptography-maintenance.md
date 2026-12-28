# NuGet cryptography maintenance

Reviewed and upgraded: 2026-12-28.

## Current findings

The repository targets .NET 10. A framework upgrade was not required. NuGet audit identified vulnerable cryptography packages in the existing dependency graphs:

| Package | Before | Remediation |
| --- | --- | --- |
| `System.Security.Cryptography.Pkcs` | 9.0.4 through EF SQL Server and 10.0.10 through WPF dependencies | Pinned to 10.0.16 by the EF layer; WPF graph resolved the remediated 10.0.16 XML dependency |
| `System.Security.Cryptography.Xml` | 10.0.10 in the WPF core project | Upgraded directly to 10.0.16 |
| EF Core SQL Server/Design | 10.0.8 | Upgraded to compatible 10.0.16 patches |

The Pkcs 9.0.4 warning came from `Microsoft.EntityFrameworkCore.SqlServer -> Microsoft.Data.SqlClient -> System.Security.Cryptography.Pkcs`. The Pkcs/Xml 10.0.10 warnings came through `Microsoft.PowerPlatform.Dataverse.Client` and the explicit WPF XML dependency.

The direct Pkcs pin belongs in `Jolisoft.Demo.EFLayer`, where SQL Server and generated EF code are owned. The direct XML pin belongs in `Jolisoft.WPFTools.Core`. EF versions remain on the 10.0 servicing line rather than jumping to EF 11. Dataverse remains at 1.2.27 because no later package version was found.

## Validation

After upgrading:

- `dotnet list .\Jolisoft.Prototypes.slnx package --vulnerable --include-transitive` reports no vulnerable packages.
- `Build-Local-Backend.ps1` builds the solution with zero warnings and zero errors.
- All 121 Web API console checks pass.
- All WPF console checks pass.

## Repeatable commands

From the repository root:

```powershell
dotnet list .\Jolisoft.Prototypes.slnx package --vulnerable --include-transitive
.\Build-Local-Backend.ps1
dotnet .\Jolisoft.Demo.WebAPI.Checks\bin\Debug\net10.0\Jolisoft.Demo.WebAPI.Checks.dll
dotnet run --project .\WPFTools\Jolisoft.WPFTools.Checks\Jolisoft.WPFTools.Checks.csproj
```

Repeat the NuGet audit after package restores or dependency upgrades. Package advisories are sourced from the configured NuGet sources and may change over time.
