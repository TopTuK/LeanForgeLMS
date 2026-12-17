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

`Mcp__IssuerBackchannelUrl` is how the MCP container fetches signing keys. `localhost:8081` is the host, not the container, so discovery goes to `lf-webapi` on the internal network instead.

Point a client at `http://localhost:8082/mcp` and sign in as in step 2.

## 4. Production

The deploy workflow builds `ghcr.io/toptuk/leanforgelms/mcpserver` and `docker-compose.production.yml` runs it behind the shared nginx-proxy.

1. Add a DNS record for `MCP_VIRTUAL_HOST`. The default is `mcp.lms.s-sidorov.ru`. nginx-proxy terminates TLS for that host and forwards plain HTTP to the container. The MCP host cannot share the API's domain under `/mcp`, because the SPA would answer the discovery URL.
2. Set the pair of public URLs. With the defaults they are:
   - `OAuthServer__Issuer` = `https://lms.s-sidorov.ru/`
   - `OAuthServer__McpResourceUrl` = `https://mcp.lms.s-sidorov.ru/mcp`
   - `Mcp__Issuer` and `Mcp__ResourceUrl` repeat those two values.
   - `Mcp__IssuerBackchannelUrl` = `http://lf-webapi:8080`
3. Create signing certificates and mount them. Put the PFX files in `./oauth-keys` on the server (the compose file mounts that directory read-only at `/app/oauth-keys`) and set in `.env`:

```bash
OAuthServer__SigningCertificatePath=/app/oauth-keys/signing.pfx
OAuthServer__SigningCertificatePassword=...
OAuthServer__EncryptionCertificatePath=/app/oauth-keys/encryption.pfx
OAuthServer__EncryptionCertificatePassword=...
```

Without those files the API signs tokens with keys that disappear on every restart, and every connected client is signed out.

4. Deploy as usual (`DeploymentGuide.md`). `LF.IdentityService` applies the OpenIddict migration on startup.
5. Authors connect to `https://mcp.lms.s-sidorov.ru/mcp`. The same address is shown on `/mcp/connect`.

Leave `OAuthServer__AllowInsecureHttp` unset in production. nginx-proxy sends `X-Forwarded-Proto: https`, and the API trusts that header.

## 5. What the client can call

Reading (`courses:read`): `list_my_courses`, `get_course`, `get_lesson`, `list_categories`, `get_lesson_part_schema`.

Editing (`courses:write`): `add_chapter`, `rename_chapter`, `add_lesson`, `update_lesson`, `replace_lesson_parts`, `append_lesson_parts`.

A token only sees the tools its scopes allow. The author can edit courses they created; an admin can edit any course.

New images, video, audio and files cannot be uploaded through MCP. Those lesson parts can only reuse storage objects that `get_lesson` already returns. Upload new media in the course editor.

`replace_lesson_parts` replaces every part of the lesson. Parts left out of the list are deleted. `add_lesson` creates the lesson first and then writes its parts; if the parts are rejected, the error names the new lesson id so the client can fix it with `replace_lesson_parts` instead of creating the lesson again.
