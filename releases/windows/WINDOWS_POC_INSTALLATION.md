# Windows standalone POC installation

Download [Helmas-POC-win-x64-latest.zip](Helmas-POC-win-x64-latest.zip). It includes the
self-contained Backend/Agent, Angular client and source snapshot. Windows x64 and a browser are
required; Docker, SQL Server, Node and a .NET installation are unnecessary for running it.

1. Unblock the downloaded ZIP in **Properties**, if Windows shows that option, and extract all files
   into a writable folder.
2. Run **Start.cmd**. On first setup, enter `y` or `yes` to trust the generated localhost HTTPS
   certificate.
3. Read **data\ACCOUNTS.txt** for generated sign-in credentials, then open **https://localhost:5501**.
4. Run **DemoEvent.cmd** to submit an event through Agent and see it in the dispatcher workspace.
5. Run **Stop.cmd** when finished. Keep the complete extracted folder, including `data`, for restart.

Full recipient instructions: [WINDOWS_START.md](../../scripts/windows-standalone/WINDOWS_START.md),
also included at the ZIP root. Each new recipient should extract the original ZIP so credentials
and certificates are generated locally. Web Push is disabled in this presentation profile.

## Verify and rebuild

Compare `Get-FileHash .\Helmas-POC-win-x64-latest.zip -Algorithm SHA256` with
[SHA256SUMS.txt](SHA256SUMS.txt).

The ZIP is tracked with Git LFS because it exceeds GitHub's regular Git file-size limit.
Contributors need Git LFS installed. After cloning an existing checkout, fetch the actual package:

```powershell
git lfs install
git lfs pull
```

When downloading from GitHub, use the ZIP file's download action. A small text file beginning with
`version https://git-lfs.github.com/spec/v1` is an LFS pointer; fetch the actual ZIP before extracting.

From the repository root with the documented SDK/Node prerequisites installed:

```powershell
powershell.exe -ExecutionPolicy RemoteSigned -File scripts/Build-Standalone.ps1
```

Successful builds retain the timestamped package under ignored `artifacts/standalone/` and replace
this folder's latest ZIP/checksum. This folder is eligible for Git; build scripts do not stage,
commit or upload it. The source snapshot excludes distribution artifacts, local plans, secrets and
runtime data. Extracted/initialized installations in this folder are ignored.

Inside the packaged `Source` snapshot, this guide is retained but the distribution ZIP/checksum
are omitted. Rebuild from that source to generate them.
