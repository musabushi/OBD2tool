namespace AudiAI.Core.Models;

/// <summary>A physical route configured and correlated by an open diagnostic session.</summary>
public sealed record UdsReadRoute(int RequestCanId, int ResponseCanId, string Transport, bool IsSimulated = false);
