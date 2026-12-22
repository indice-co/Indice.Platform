## Platform context (Cases, v8.64.1)
@<platform-root>/docs/agents/CAPABILITIES.md
@<platform-root>/docs/agents/features/Cases/anatomy.md
@<platform-root>/docs/agents/features/Cases/domain.md
Read integration.md before changing host setup or implementing an extension point:
<platform-root>/docs/agents/features/Cases/integration.md
Keep `CaseServerOptions.PathPrefix = "/api"`: the workflow engine calls `api/manage/workflow-integration/*` on the loopback address.
Custom Elsa activities belong in the assembly returned by `GetWorkflowAssembly`; derive from `BaseCaseActivity` and use `ICasesManager`.
