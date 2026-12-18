// Service nad projekty — čistá doména: žádné ASP.NET Core, žádné DTO.
//
// Tenhle soubor NEMĚŇ.

public sealed record Project(string Id, string Name, string OwnerId, string DeployToken); // DeployToken z API nesmí nikdy odejít

public interface IProjectService
{
    IReadOnlyList<Project> ListFor(string ownerId);
    Project GetFor(string ownerId, string projectId);
    Project Create(string ownerId, string name);
}

public sealed class ProjectService : IProjectService
{
    // singleton → souběžné requesty → zámek (Go: sync.Mutex kolem mapy)
    readonly Lock _gate = new();
    readonly Dictionary<string, Project> _projects = new()
    {
        ["p1"] = new("p1", "Apollo", "u1", "tok-apollo"),
        ["p2"] = new("p2", "Gemini", "u2", "tok-gemini"),
    };
    int _nextId = 3;

    public IReadOnlyList<Project> ListFor(string ownerId)
    {
        lock (_gate) return [.. _projects.Values.Where(p => p.OwnerId == ownerId).OrderBy(p => p.Id, StringComparer.Ordinal)];
    }

    public Project GetFor(string ownerId, string projectId)
    {
        lock (_gate)
        {
            if (!_projects.TryGetValue(projectId, out var project)) throw new NotFoundException("project", projectId);
            if (project.OwnerId != ownerId) throw new AccessDeniedException($"project {projectId} belongs to someone else");
            return project;
        }
    }

    public Project Create(string ownerId, string name)
    {
        lock (_gate)
        {
            var id = $"p{_nextId++}";
            var project = new Project(id, name, ownerId, $"tok-{id}");
            _projects[id] = project;
            return project;
        }
    }
}
