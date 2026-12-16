## Platform context (Workers, v8.64.1)
@<platform-root>/docs/agents/CAPABILITIES.md
@<platform-root>/docs/agents/features/Workers/anatomy.md
@<platform-root>/docs/agents/features/Workers/domain.md
Workers is a dashboard over the Indice.Hosting worker tables (schema `work`); it has no Core and owns no entities.
Run it in a back-office host, not in the process that calls AddWorkerHost(); point ConfigureDbContext at the workers' database.
Read integration.md before changing host setup or implementing an extension point:
<platform-root>/docs/agents/features/Workers/integration.md
