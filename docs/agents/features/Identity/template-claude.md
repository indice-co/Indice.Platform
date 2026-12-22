## Platform context (Identity, v8.64.1)
@<platform-root>/docs/agents/CAPABILITIES.md
@<platform-root>/docs/agents/features/Identity/anatomy.md
@<platform-root>/docs/agents/features/Identity/domain.md
Read integration.md before changing host setup, scopes/policies, or implementing an extension point
(grants, `IIdentityValidationActivity`, `ISignInGuard<TUser>`, sign-in log enrichers, UI page overrides):
<platform-root>/docs/agents/features/Identity/integration.md
The libraries multi-target net8.0 (IdentityServer4) and net9.0/net10.0 (Duende); host code that touches IdentityServer types must respect the host's TFM.
