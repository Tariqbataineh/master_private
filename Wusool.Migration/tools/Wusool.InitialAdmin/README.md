# One-time initial WUSOOL Admin

## Exposed pending authenticator — private rotation

If enrollment succeeded but the key was exposed **before activation**, do not run `enroll/resume` (that shows the same key). Use a private, unrecorded local terminal, with no transcript or screenshot sharing:

```powershell
Set-Location 'C:\Users\user\Desktop\master code\Wusool.Migration'
dotnet run --project tools/Wusool.InitialAdmin -- request-authenticator-rotation
dotnet run --project tools/Wusool.InitialAdmin -- rotate-authenticator
```

The first command asks for the existing password using hidden input and emails a purpose-specific Identity verification token to the already verified approved mailbox. The second asks privately for the existing password and that actual delivered token, then rotates through `UserManager.ResetAuthenticatorKeyAsync`, rotates the security stamp and audits the transaction. It keeps the exact identity, password and roleless `mfa-pending` state. The old TOTP key and rotation token cease to verify. No privileges are activated.

Replace the old authenticator entry with the **setup key shown only in that local terminal**, using Google Authenticator **+ → Enter a setup key**, with Type **Time based**. Settings: TOTP SHA1, six digits, 30 seconds and issuer WUSOOL. Use a private Windows Terminal with a monospace font. Press a key after manual entry to close the alternate screen. Clearing is not a guarantee against terminal scrollback/recording; the terminal must remain private from the start. Do not send the key, email token, password, terminal output or screenshot to chat. Do not copy the old exposed entry into the new one.

Then run `dotnet run --project tools/Wusool.InitialAdmin -- activate` privately and enter the existing password and a code from the new authenticator entry. Activated/expired/inconsistent accounts cannot use this pending-only rotation flow. There is no manual Identity-table edit or activated-account recovery bypass.

Rotation test result: `initial-admin-private-rotation.trx`, three passed. Tests verify wrong password/proof refusal, confirmation-token/purpose separation, old-key and token-replay rejection, password/identity preservation, no grant before activation, normal new-key MFA login and refusal after activation. These isolated tests do not claim live owner verification or a completed real rotation.

Owner-approved identity: `tariqbataineh124@gmail.com`. Existing **Admin** role with exactly `admin.read`, `admin.write`, `security.accounts.read`, `security.accounts.manage`, `security.permissions.manage`, `security.admins.manage`. “Super Admin” is this approved permission set, not a new role or security bypass.

This is a local Windows operator CLI; no HTTP endpoint, startup seed, default password, schema migration or credential arguments. Normal independent approval rules remain unchanged after initialization.

## Prerequisites

- Existing local Windows-authenticated Wusool_Dev, compatibility mode, 136 tables, 24 applied migrations and none pending. First initialization requires empty Identity/grant tables; existing accounts are never adopted.
- Protected secret store (`wusool-migration-foundation-web`): `RegistrationEmail:Host`, `Port` (authenticated STARTTLS), `Username`, `Password`, `From`, and HTTPS root `PublicOrigin`. No settings/credentials in source or chat.
- `VisitorLoginIntegration:DataProtectionKeyPath` configured to the existing app-specific path `%LOCALAPPDATA%\Wusool.Migration\Development\DataProtection-Keys`, with the existing verifier's protected owner/System-only ACL, no reparse points, and DPAPI encryption. CLI reuses that application/key configuration. Preserve the key directory across restarts; do not generate ephemeral email tokens.
- Private interactive terminal controlled by the approved owner/operator; no terminal transcript, output redirection, or credential sharing. CLI mutation commands reject redirected stdin/stdout.

From the solution root:

```powershell
dotnet run --project tools/Wusool.InitialAdmin -- check
dotnet run --project tools/Wusool.InitialAdmin -- begin
dotnet run --project tools/Wusool.InitialAdmin -- enroll
dotnet run --project tools/Wusool.InitialAdmin -- activate
```

`check` is read-only. `begin` asks for the explicit operator approval reference; validates real SMTP before writing; creates only the approved passwordless, roleless pending Identity and existing PlatformSetting marker, then emails an actual Identity confirmation token. SMTP failure leaves pending state and does not claim delivery. Resending requires an explicit `begin` retry with the same approval; there is no automated retry.

`enroll` / `first` asks privately for the delivered token and owner-chosen password twice. Identity confirms the actual token and sets that password. The owner privately enters the displayed setup key into their authenticator (TOTP SHA1 / 6 digits / 30 seconds). No roles or grants exist at this stage. `resume` requires the verified owner's password and displays the same setup key without resetting it. Never put this key, email token or password in chat or a file.

`activate` requires the private password and actual authenticator code. Identity MFA, Admin assignment, exact six grants, security-stamp rotation, audit and **permanent activated marker** commit in one serializable transaction. No partial privilege grant on failure. A subsequent bootstrap call cannot activate again, even if role assignments later change. The initializer never resets/removes the marker; expired (24-hour) or inconsistent pending state requires separate operator review, not automatic cleanup or adoption.

Then use ordinary `/admin/html/admin-login.html` with MFA. Sensitive management still requires the existing five-minute step-up; independent future Admin transitions retain separate requester/reviewer/target requirements.

## Current execution

Build passed with zero warnings/errors. `initial-admin-initialization-final.trx`: **3 tests passed**, validating actual Identity confirmation token/password/TOTP semantics, no-write missing SMTP behavior, exact grants, normal MFA login/Admin authorization, expired-state refusal and permanent closure. Positive tests use the existing isolated relational fixture and do not claim delivered email or real SQL activation.

Live `check`: Wusool_Dev / 136 tables; users=0, roles=0, marker absent; SMTP=false, PublicOrigin=false, explicit protected keys=false; writes=false. Actual activation is therefore **blocked**, not claimed complete. No secondary SQL database, real Identity provisioning, schema change or Git push.

## Current manual-key display

QR rendering and its dependency have been removed. Run `dotnet run --project tools/Wusool.InitialAdmin -- enroll`, choose `resume`, and enter the existing password privately. This uses the existing `ResumeEnrollment` owner verification and displays the current key without resetting or rotating it. Google Authenticator: **+ → Enter a setup key**, account **WUSOOL**, Type **Time based** (SHA1 / 6 digits / 30 seconds). Press a key to close the alternate-screen display. No extra key file, log, clipboard or external service is used. Do not enable terminal recording/transcription or share screenshots. Terminal capture cannot be prevented by the application. Explicit rotation commands remain separately protected and are not invoked by resume.
