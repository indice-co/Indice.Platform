## Platform context (Messages, v8.64.1)
@<platform-root>/docs/agents/CAPABILITIES.md
@<platform-root>/docs/agents/features/Messages/anatomy.md
@<platform-root>/docs/agents/features/Messages/domain.md
Read integration.md before changing host setup or implementing an extension point:
<platform-root>/docs/agents/features/Messages/integration.md
API host and worker must use the same dispatcher and file store, and the same contact resolver. Never run a Quartz worker (`AddMessageJobs`) and an Azure Functions worker (`AddMessageFunctions`) against the same queues.
