namespace YifyCommon.Models.Utilities;

public enum MovieDuplicateKey { ExternalId, ImdbCode }

public sealed record DuplicateGroup(string Key, long Count);
