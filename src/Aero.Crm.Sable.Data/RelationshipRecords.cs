using AeroDB.Sable;
using System.Text.Json.Serialization;

namespace Aero.Crm.Sable.Data;

public sealed class ContactRecord : SableDocument
{
    public long WorkspaceId { get; set; }
    public string Name { get; set; } = "";
    public string Kind { get; set; } = "";
    public string? Email { get; set; }
    public string? Phone { get; set; }
    public string? Company { get; set; }
    public string? JobTitle { get; set; }
    public long? OwnerMemberId { get; set; }
    public DateTimeOffset CreatedOn { get; set; }
    public long CreatedByMemberId { get; set; }
}

public sealed class ContractContactLinkRecord : SableDocument
{
    public long WorkspaceId { get; set; }
    public long ContactId { get; set; }
    public string SourceIdentity { get; set; } = "";
    public string SolicitationKey { get; set; } = "";
    public string SolicitationNumber { get; set; } = "";
    public string NoticeId { get; set; } = "";
    public string ContractTitle { get; set; } = "";
    public string Organization { get; set; } = "";
    public string SourceRole { get; set; } = "";
    public string? Address { get; set; }
    public string? WebsiteUrl { get; set; }
    public string? SourceUrl { get; set; }
    public DateTimeOffset CreatedOn { get; set; }
    public long CreatedByMemberId { get; set; }
}

public sealed class ActivityRecord : SableDocument
{
    public long WorkspaceId { get; set; }
    public long ContactId { get; set; }
    public long? ContractLinkId { get; set; }
    public string? RequestId { get; set; }
    public string Kind { get; set; } = "";
    public string Body { get; set; } = "";
    public DateTimeOffset OccurredOn { get; set; }
    public DateTimeOffset CreatedOn { get; set; }
    public long CreatedByMemberId { get; set; }
}

public sealed class FollowUpRecord : SableDocument, IVersioned
{
    public long WorkspaceId { get; set; }
    public long ContactId { get; set; }
    public string Title { get; set; } = "";
    public string DueDate { get; set; } = "";
    public long OwnerMemberId { get; set; }
    public bool IsComplete { get; set; }
    public DateTimeOffset CreatedOn { get; set; }
    public long CreatedByMemberId { get; set; }
    public DateTimeOffset? ModifiedOn { get; set; }
    public long? ModifiedByMemberId { get; set; }
    public long Version { get; set; }
}

public sealed class OpportunityRecord : SableDocument, IVersioned
{
    public long WorkspaceId { get; set; }
    public long ContactId { get; set; }
    public string Title { get; set; } = "";
    public decimal Amount { get; set; }
    public string Stage { get; set; } = "";
    public string NextStep { get; set; } = "";
    public string DueDate { get; set; } = "";
    public long OwnerMemberId { get; set; }
    public DateTimeOffset CreatedOn { get; set; }
    public long CreatedByMemberId { get; set; }
    public DateTimeOffset? ModifiedOn { get; set; }
    public long? ModifiedByMemberId { get; set; }
    public long Version { get; set; }
}

[JsonSerializable(typeof(ContactRecord))]
[JsonSerializable(typeof(ContractContactLinkRecord))]
[JsonSerializable(typeof(ActivityRecord))]
[JsonSerializable(typeof(FollowUpRecord))]
[JsonSerializable(typeof(OpportunityRecord))]
public partial class RelationshipJsonContext : JsonSerializerContext;

public static class RelationshipSchema
{
    public static void Configure(StoreOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        options.Schema.For<ContactRecord>().TableName("crm_contact").Index(row => row.WorkspaceId);
        var contractContacts = options.Schema.For<ContractContactLinkRecord>().TableName("crm_contract_contact");
        contractContacts.Index(row => new { row.WorkspaceId, row.SourceIdentity });
        contractContacts.Index(row => new { row.WorkspaceId, row.SolicitationKey, row.SourceIdentity }, index => index.IsUnique());
        var activity = options.Schema.For<ActivityRecord>().TableName("crm_activity");
        activity.Index(row => row.ContactId);
        activity.Index(row => row.ContractLinkId);
        var followUps = options.Schema.For<FollowUpRecord>();
        followUps.TableName("crm_follow_up").Index(row => row.WorkspaceId);
        followUps.UseOptimisticConcurrency = true;
        var opportunities = options.Schema.For<OpportunityRecord>();
        opportunities.TableName("crm_opportunity").Index(row => row.WorkspaceId);
        opportunities.UseOptimisticConcurrency = true;
    }
}
