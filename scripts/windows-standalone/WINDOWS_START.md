# Helmas standalone POC

Windows x64 with a browser. No Docker, SQL Server, Node or .NET installation is needed.
Use this package for a local presentation, under one Windows account.

`Source` contains the project source, tests, migrations and build instructions in `Source\docs\APPLICATION_SETUP.md`.
Rebuilding needs the documented SDK/Node tools; running this ZIP does not. Local secrets and build outputs are excluded.

1. Right-click the downloaded ZIP → **Properties → Unblock**, if shown. Extract it to a writable folder.
2. Double-click **Start.cmd**. First run asks to trust a new localhost HTTPS certificate; type `y` or `yes` (any case).
3. Open **data\ACCOUNTS.txt** for the generated dispatcher and technician passwords.
4. Open **https://localhost:5501** and sign in. Backend and Agent create/migrate their own SQLite databases automatically.
5. Double-click **DemoEvent.cmd** to submit a report through Agent. Watch it appear for the dispatcher.
6. Double-click **Stop.cmd** after the presentation. Start again with **Start.cmd**.

Keep the entire extracted folder, including `data`, for later runs. Keep its generated credentials
private. Send the original uninitialized ZIP to another person, not your initialized folder.
Setup restricts folder permissions to your Windows account and SYSTEM. It does not need administrator access.

Backend/client uses port **5501**; Agent uses **5502**. Existing SQL Server/Docker installations on
5001/5002 are independent. Close another POC using 5501/5502 before starting this one.

Startup errors: read `data\Backend.err.log`, `Backend.out.log`, `Agent.err.log` and `Agent.out.log`.
Do not delete data to fix an error. Partial setup fails without overwriting its files.
Database migrations are embedded in the executables; `migrations\*.sql` is a review copy for empty
databases, not an upgrade script to run manually. No existing SQL Server data is imported or changed.

Web Push is disabled. Login, events, workflow, comments, inbox and live updates work locally.
Stop.cmd terminates only this folder's recorded processes; SQLite retains committed data and
incomplete leased work is recovered on restart. This is a POC launcher, not a Windows service installer.
