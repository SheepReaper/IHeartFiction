using IHFiction.SharedKernel.AgentSkills;

namespace IHFiction.FictionApi.Features.AgentAccess;

internal static class AgentSkillsExtensions
{
    private const string AgentSkillsIndexPath = "/.well-known/agent-skills/index.json";
    private const string AgentSkillsBasePath = "/.well-known/agent-skills";

    extension(IEndpointRouteBuilder builder)
    {
        public IEndpointRouteBuilder MapAgentSkills()
        {
            builder.MapMethods(AgentSkillsIndexPath, [HttpMethods.Get, HttpMethods.Head], static () =>
                Results.Json(AgentSkillsCatalog.CreateDiscoveryDocument(), contentType: "application/json"))
                .ExcludeFromDescription();

            builder.MapMethods(
                $"{AgentSkillsBasePath}/{{skillName}}/SKILL.md",
                [HttpMethods.Get, HttpMethods.Head],
                static (string skillName) => string.Equals(skillName, AgentSkillsCatalog.ReadContentSkillName, StringComparison.OrdinalIgnoreCase)
                        ? Results.Text(AgentSkillsCatalog.ReadContentSkillMarkdown, "text/markdown; charset=utf-8")
                        : Results.NotFound())
                .ExcludeFromDescription();

            return builder;
        }
    }

}
