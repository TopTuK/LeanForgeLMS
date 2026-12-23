# MCP server setup

Course authors (Instructor, Course creator, Admin) can read and edit their courses from Claude, Cursor and VS Code. The client signs in with the author's school account. There is no shared API key.

Two processes are involved:

- `LF.WebApi` is the OAuth authorization server (OpenIddict). It signs in the author, records consent, and issues tokens with the scopes `courses:read` and `courses:write`.
- `LF.McpServer` is the MCP endpoint, `POST /mcp`. It checks those tokens and reads or writes courses only by calling `LF.CourseService` over gRPC. It has no database and no file storage of its own.

The in-app pages are `/mcp` (what the feature is, for everyone) and `/mcp/connect` (the connection steps, for authors).

## 1. Run it with Aspire

```bash
dotnet run --project LeanForgeLMS.AppHost
```

The AppHost starts Postgres, MinIO, the SPA, the API and `lf-mcpserver`, and gives both sides the same issuer and resource URL.

- MCP address: `http://localhost:5310/mcp`
- Authorization server: the API's HTTP address, `http://localhost:5207/`. The dev HTTPS certificate is not used, because several MCP clients reject it.

`LF.IdentityService` applies the `AddOpenIddict` migration when it starts. That creates the tables that store registered clients and consents.

## 2. Connect a client locally

1. In the client, add a remote MCP server of type HTTP with the address `http://localhost:5310/mcp`. Do not point it at a local command.
2. The client opens the school sign-in. Sign in as an Instructor, Course creator or Admin. In Development, `GET /api/dev-auth/CourseCreator` signs in a course-creator persona.
3. Approve the consent screen. Denying it connects nothing.
4. Ask the client to list your courses.

A student account is refused. An author who later loses the role loses MCP access the next time the client refreshes its token.

Cursor: Settings, then MCP, then add a server, type HTTP, paste the address.

Claude: add a custom connector and paste the address as a remote MCP server.

VS Code, in the user MCP config or in `.vscode/mcp.json`:

```json
{
  "servers": {
    "leanforge": {
      "type": "http",
      "url": "http://localhost:5310/mcp"
    }
  }
}
```

## 3. Docker Compose

`docker compose up --build` publishes the MCP endpoint on host port `MCP_HOST_PORT` (default **8082**) and the API on `WEBAPI_HOST_PORT` (default **8081**).

These values are set in `docker-compose.yml` and must stay in pairs. The token's issuer and audience are the browser-facing URLs, and the MCP server only accepts tokens that match:

| Setting | Value |
| --- | --- |
| `OAuthServer__Issuer` | `http://localhost:8081/` |
| `OAuthServer__McpResourceUrl` | `http://localhost:8082/mcp` |
| `OAuthServer__AllowInsecureHttp` | `true` (this compose file has no TLS) |
| `Mcp__Issuer` | `http://localhost:8081/` |
| `Mcp__ResourceUrl` | `http://localhost:8082/mcp` |
| `Mcp__IssuerBackchannelUrl` | `http://lf-webapi:8080` |

`Mcp__IssuerBackchannelUrl` is how the MCP container fetches signing keys. `localhost:8081` is the host, not the container, so discovery goes to `lf-webapi` on the internal network instead. Those requests keep the public issuer `Host` so the discovery document still advertises JWKS on the issuer URL.

Point a client at `http://localhost:8082/mcp` and sign in as in step 2.

The address shown on the SPA's `/mcp/connect` page is baked in when the SPA is built, from the `VITE_MCP_RESOURCE_URL` build argument of `LF.WebApi/Dockerfile`. `docker-compose.yml` passes the local address, the production workflow passes `https://<MCP_VIRTUAL_HOST>/mcp`, and any build without it shows the production address. Keep it equal to `OAuthServer__McpResourceUrl`.

## 4. Production

The deploy workflow builds `ghcr.io/toptuk/leanforgelms/mcpserver` and `docker-compose.production.yml` runs it behind the shared nginx-proxy.

1. Add a DNS record for `MCP_VIRTUAL_HOST`. The default is `lms-mcp.s-sidorov.ru`. The shared certificate is a wildcard for `*.s-sidorov.ru`, which covers one subdomain level, so the MCP host stays at that one level. nginx-proxy terminates TLS for that host and forwards plain HTTP to the container. The MCP host cannot share the API's domain under `/mcp`, because the SPA would answer the discovery URL. The nginx-proxy files for this host are in `DeploymentGuide.md`.
2. Set the pair of public URLs. With the defaults they are:
   - `OAuthServer__Issuer` = `https://lms.s-sidorov.ru/`
   - `OAuthServer__McpResourceUrl` = `https://lms-mcp.s-sidorov.ru/mcp`
   - `Mcp__Issuer` and `Mcp__ResourceUrl` repeat those two values.
   - `Mcp__IssuerBackchannelUrl` = `http://lf-webapi:8080`
3. Create two certificates and mount them. These are not the site's TLS certificate (nginx-proxy already has that). OpenIddict uses one certificate to sign access tokens and a second to encrypt refresh tokens and authorization codes. Both must be PKCS#12 (`.pfx`) files that contain the private key. Self-signed is enough: browsers never see them. Aspire and `dotnet run` in Development generate their own dev certificates, so this step is for Docker and production only.

   Set both paths. If either path setting is left blank, the API (outside Development) logs a warning and falls back to keys that disappear on every restart, so every connected client is signed out. If a path is set but the file is missing or the container cannot read it, the API does not start: restore the PFX and check its permissions (step below). Replacing either file later signs every client out too, so keep a copy of the PFX files somewhere safe and do not commit them.

   On the server (or any machine with OpenSSL), from an empty directory:

```bash
openssl req -x509 -newkey rsa:2048 -keyout signing.key -out signing.crt -days 730 -nodes \
  -subj "/CN=LeanForge MCP signing" -addext "keyUsage=digitalSignature"
openssl pkcs12 -export -out signing.pfx -inkey signing.key -in signing.crt

openssl req -x509 -newkey rsa:2048 -keyout encryption.key -out encryption.crt -days 730 -nodes \
  -subj "/CN=LeanForge MCP encryption" -addext "keyUsage=keyEncipherment"
openssl pkcs12 -export -out encryption.pfx -inkey encryption.key -in encryption.crt

rm signing.key signing.crt encryption.key encryption.crt
```

   `openssl pkcs12 -export` asks for an export password. That password is what goes in `.env` below; the two files can use different passwords.

   On Windows, PowerShell can write the same two files. The passwords you type are the ones `.env` must repeat:

```powershell
New-Item -ItemType Directory -Force oauth-keys | Out-Null
$signing = New-SelfSignedCertificate -Subject "CN=LeanForge MCP signing" -CertStoreLocation "Cert:\CurrentUser\My" -KeyAlgorithm RSA -KeyLength 2048 -KeyExportPolicy Exportable -KeyUsage DigitalSignature -NotAfter (Get-Date).AddYears(2)
$encryption = New-SelfSignedCertificate -Subject "CN=LeanForge MCP encryption" -CertStoreLocation "Cert:\CurrentUser\My" -KeyAlgorithm RSA -KeyLength 2048 -KeyExportPolicy Exportable -KeyUsage KeyEncipherment -NotAfter (Get-Date).AddYears(2)
Export-PfxCertificate -Cert $signing -FilePath .\oauth-keys\signing.pfx -Password (Read-Host "Signing PFX password" -AsSecureString)
Export-PfxCertificate -Cert $encryption -FilePath .\oauth-keys\encryption.pfx -Password (Read-Host "Encryption PFX password" -AsSecureString)
```

   Copy `signing.pfx` and `encryption.pfx` into `./oauth-keys` next to `docker-compose.production.yml` on the server. That directory is mounted read-only at `/app/oauth-keys`, and the API container runs as UID `1654` (`APP_UID` of the .NET images), not as the deploy user, so give that UID read access without opening the files to everyone:

```bash
sudo chown -R 1654:"$(id -g)" oauth-keys
chmod 750 oauth-keys && chmod 640 oauth-keys/*.pfx
```

   Set in `.env`:

```bash
OAuthServer__SigningCertificatePath=/app/oauth-keys/signing.pfx
OAuthServer__SigningCertificatePassword=...
OAuthServer__EncryptionCertificatePath=/app/oauth-keys/encryption.pfx
OAuthServer__EncryptionCertificatePassword=...
```

4. Deploy as usual (`DeploymentGuide.md`). `LF.IdentityService` applies the OpenIddict migration on startup.
5. Authors connect to `https://lms-mcp.s-sidorov.ru/mcp`. The same address is shown on `/mcp/connect`.

Store the four `OAuthServer__*Certificate*` values as repository secrets with those exact names. `Manual sync production .env` writes them into the server `.env` and refuses to run when any of them is missing.

Leave `OAuthServer__AllowInsecureHttp` unset in production. nginx-proxy sends `X-Forwarded-Proto: https`, and the API trusts that header.

## 5. What the client can call

Reading (`courses:read`): `list_my_courses`, `get_course`, `get_lesson`, `list_categories`, `get_lesson_part_schema`.

Editing (`courses:write`): `add_chapter`, `rename_chapter`, `add_lesson`, `update_lesson`, `replace_lesson_parts`, `append_lesson_parts`.

A token only sees the tools its scopes allow. The author can edit courses they created; an admin can edit any course.

New images, video, audio and files cannot be uploaded through MCP. Those lesson parts can only reuse storage objects that `get_lesson` already returns. Upload new media in the course editor.

`replace_lesson_parts` replaces every part of the lesson. Parts left out of the list are deleted, and an explicit `[]` deletes them all. `add_lesson` saves the lesson and its parts together: if a part is rejected, no lesson is created and the client can simply retry. `append_lesson_parts` adds parts after the current ones on the server, so two clients appending at the same time both keep their parts. `update_lesson` changes only the title and the preview flag.
