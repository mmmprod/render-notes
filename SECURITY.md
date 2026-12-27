# Security

Please report a vulnerability privately: **Security** tab, then **Report a vulnerability**. If that button is not there, open an issue that only says you found something, without the details: you will be told where to send them. Only the latest release is maintained.

## What the app can and cannot do

- It runs in the Windows app sandbox (AppContainer) and declares no capability: no Internet, no local network, no broad file access. The release is not built if the package declares one.
- It reaches its own private folder and the folders the person picked in the Windows dialog, nothing else. Its private folder holds the settings and one small picture per video, so the list comes back at once.
- Its page is served by the app itself, without a port or a server. A content security policy forbids any outside resource, and any navigation elsewhere is cancelled.
- Discarding goes through the Windows Recycle Bin. Deleting for good exists, one file at a time, after a warning.

## How a release is made

- Built by GitHub Actions from the tagged code, with actions pinned to exact versions. Building has no write access to the repository; a separate step publishes.
- Signed with a certificate made for that single build. Its key cannot be exported and disappears with the machine.
- The installer trusts that certificate only while it installs, then removes it. The release is not published if the certificate is still trusted afterwards.
- Each zip carries a proof of origin: `gh attestation verify RenderNotes-2.9.4.zip --repo mmmprod/render-notes`.

Because every build has its own certificate, an update comes from this page only: the app never updates itself.
