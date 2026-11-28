namespace AgentPet.Providers;

public interface IQuotaProvider
{
    string ProviderId { get; }

    Task<QuotaSnapshot> GetSnapshotAsync(CancellationToken cancellationToken);
}