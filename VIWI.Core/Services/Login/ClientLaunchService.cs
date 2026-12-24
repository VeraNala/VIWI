using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using static VIWI.Core.GlobalServices;

namespace VIWI.Services.Login;

internal sealed class ClientLaunchRequest
{
    public Guid RequestId { get; set; } = Guid.NewGuid();
    public int SourceProcessId { get; set; }
    public DateTime CreatedUtc { get; set; } = DateTime.UtcNow;
    public LoginRegion Region { get; set; } = LoginRegion.Unknown;
    public LoginSnapshot Snapshot { get; set; } = new();
    public int ServiceAccountIndex { get; set; }
    public bool IsExpired => DateTime.UtcNow - CreatedUtc > TimeSpan.FromMinutes(1);
}
internal sealed class ClientLaunchService
{
    private const string Name = "ClientLaunchRequest";
    public const string EnvironmentVariable = "VIWI_LAUNCH_REQUEST";
    private readonly string _requestDirectory;
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        IgnoreReadOnlyProperties = true
    };
    public ClientLaunchService()
    {
        _requestDirectory = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "VIWI", "LaunchRequests");
    }

    private string GetRequestPath(Guid requestId)
    {
        return Path.Combine(_requestDirectory, $"{requestId:N}.json");
    }

    public ClientLaunchRequest? CreateRequest(LoginRegion region, LoginSnapshot snapshot, int serviceAccountIndex)
    {
        if (!snapshot.HasMinimumIdentity)
        {
            PluginLog.Warning("Cannot create request: invalid snapshot.");
            return null;
        }

        var request = new ClientLaunchRequest
        {
            RequestId = Guid.NewGuid(),
            SourceProcessId = Environment.ProcessId,
            CreatedUtc = DateTime.UtcNow,
            Region = region,
            Snapshot = snapshot.Copy(),
            ServiceAccountIndex = serviceAccountIndex
        };

        try
        {
            Directory.CreateDirectory(_requestDirectory);

            var path = GetRequestPath(request.RequestId);
            var json = JsonSerializer.Serialize(request, JsonOptions);

            File.WriteAllText(path, json);

            PluginLog.Information($"Created launch request {request.RequestId} " + $"for {region}: {snapshot}");

            return request;
        }
        catch (Exception ex)
        {
            PluginLog.Error(Name, ex, "Failed to create launch request.");

            return null;
        }
    }
    public void RemoveRequest(Guid requestId)
    {
        try
        {
            var path = GetRequestPath(requestId);

            File.Delete(path);
        }
        catch (Exception ex)
        {
            PluginLog.Error(Name, ex, $"Failed to remove launch request {requestId}.");
        }
    }
    public ClientLaunchRequest? ConsumeRequest()
    {
        var value = Environment.GetEnvironmentVariable(EnvironmentVariable);

        if (!Guid.TryParse(value, out var requestId))
            return null;

        // Prevent duplicate requests
        Environment.SetEnvironmentVariable(EnvironmentVariable, null);

        var path = GetRequestPath(requestId);
        var claimedPath = $"{path}.{Environment.ProcessId}.claimed";

        try
        {
            File.Move(path, claimedPath);

            var json = File.ReadAllText(claimedPath);

            var request = JsonSerializer.Deserialize<ClientLaunchRequest>(json, JsonOptions);

            if (request == null || request.RequestId != requestId || request.IsExpired || request.SourceProcessId == Environment.ProcessId || request.Snapshot == null || !request.Snapshot.HasMinimumIdentity)
            {
                PluginLog.Warning("Invalid or expired launch request.");
                return null;
            }

            PluginLog.Information($"Consumed launch request {requestId} " + $"for {request.Region}: {request.Snapshot}");
            return request;
        }
        catch (Exception ex)
        {
            PluginLog.Error(Name, ex, $"Failed to consume launch request {requestId}.");

            return null;
        }
        finally
        {
            try
            {
                File.Delete(claimedPath);
            }
            catch (Exception ex)
            {
                PluginLog.Error(Name, ex, "Failed to clean up claimed launch request.");
            }
        }
    }
}