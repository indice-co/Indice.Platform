## Platform context (Risk, v8.64.1)
@<platform-root>/docs/agents/CAPABILITIES.md
@<platform-root>/docs/agents/features/Risk/anatomy.md
@<platform-root>/docs/agents/features/Risk/domain.md
Read integration.md before changing host setup or implementing an extension point (a new `RiskRule`, `RuleOptions`, or store):
<platform-root>/docs/agents/features/Risk/integration.md
A new rule = `RiskRule` + `RuleOptions` subclass + `RuleOptionsValidator<T>`, registered with `AddRule<...>(name)`; assign `Options` from `IOptionsSnapshot<T>` or the rule never runs.
