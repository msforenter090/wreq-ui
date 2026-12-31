using Wreq.Web.Api;

namespace Wreq.Web.Projects;

public interface IProjectReader
{
    Task<ApiResult<ProjectContent>> ReadAsync(string key, CancellationToken ct);
}

public sealed class ProjectReader(IProjectApi projects, IItemApi items, ILinkApi links) : IProjectReader
{
    public async Task<ApiResult<ProjectContent>> ReadAsync(string key, CancellationToken ct)
    {
        var reading = (Project: projects.GetAsync(key, ct), Workflow: projects.GetWorkflowAsync(key, ct), Items: items.ListAsync(key, ct));
        var (project, workflow, itemList) = (await reading.Project, await reading.Workflow, await reading.Items);
        if ((project.Error ?? workflow.Error ?? itemList.Error) is { } error)
        {
            return error;
        }

        // Not at the same time: a new item could otherwise be here without the link it was made with.
        var linkList = await links.ListAsync(key, ct);
        return linkList.Select(all => new ProjectContent(project.Value, workflow.Value, itemList.Value, all));
    }
}
