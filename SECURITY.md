# Security Policy

## Supported Versions

Security fixes are applied to the latest commit on the `main` branch.

| Branch / Version | Supported |
| ---------------- | --------- |
| `main` (latest)  | Yes       |
| Older commits    | No        |

## Reporting a Vulnerability

Please **do not** report security vulnerabilities through public GitHub issues.

Instead, report vulnerabilities privately using **GitHub Security Advisories** ("Report a vulnerability" under the repository's **Security** tab) or by contacting the repository maintainers directly.

Include as much of the following as possible:
- Affected microservice(s) and endpoint(s) or component(s)
- Steps to reproduce or proof of concept
- Potential security impact (e.g., cross-tenant access, auth bypass, secret exposure)
- Any suggested remediation

We aim to acknowledge reports within **48 hours** and provide a remediation timeline within **7 days**.

## Security Architecture Highlights

- **Authentication & RBAC**: All public API endpoints (`/api/v1/*`) require JWT Bearer authentication (OIDC asymmetric RS256/PS256/ES256 or HS256 symmetric key) and role-based authorization via `Fleet.Shared.Auth`.
- **Multi-Tenant Isolation**: Tenant context is derived from verified JWT `tenant_id` / `tid` claims. Fallback `X-Tenant-ID` headers are restricted to Development environments only.
- **Internal Service Calls**: Service-to-service endpoints (`/api/internal/*` and `FuelMlSidecar`) validate `X-Internal-Api-Key` using constant-time SHA-256 comparison and should only be reachable on internal Docker/cluster networks.
- **Secrets Management**: Never commit database passwords, broker credentials, JWT signing keys, or API keys. Use `.env` (gitignored), `dotnet user-secrets`, or a secrets manager.
- **MQTT & Telemetry**: Anonymous broker access is disabled in production configuration; device topic paths are verified against payload identifiers.
