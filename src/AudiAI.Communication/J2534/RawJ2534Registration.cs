namespace AudiAI.Communication.J2534;

/// <summary>
/// One installed SAE J2534 PassThru provider as it appears in the registry.
/// This is raw discovery data: no DLL has been loaded at this point.
/// </summary>
public sealed record RawJ2534Registration(
    string Name,
    string Vendor,
    string FunctionLibrary,
    string ConfigApplication,
    bool From32BitView);
