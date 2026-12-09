using System.Runtime.InteropServices;

namespace AudiAI.VwDpduProbe;

/// <summary>
/// Inläsning av VW PDUAPI-dll:en med ISO 22900-2-signaturer från den lokala
/// headern <c>pdu_api.h</c>. Strukturer valideras innan någon pekare läses.
/// </summary>
public static class PduNative
{
    /// <summary>PDU_IT_MODULE_ID = 0x1600.</summary>
    public const uint ModuleItemType = 0x1600;

    /// <summary>Övre gräns för acceptabla modulposter (skydd mot layout-fel).</summary>
    public const uint MaxModuleEntries = 64;

    private const string EntryConstruct = "PDUConstruct";
    private const string EntryDestruct = "PDUDestruct";
    private const string EntryGetModuleIds = "PDUGetModuleIds";
    private const string EntryDestroyItem = "PDUDestroyItem";

    [StructLayout(LayoutKind.Sequential)]
    public struct PduModuleItem
    {
        public uint ItemType;
        public uint NumEntries;
        public IntPtr ModuleData;
    }

    [StructLayout(LayoutKind.Sequential)]
    public struct PduModuleData
    {
        public uint ModuleTypeId;
        public uint HMod;
        public IntPtr VendorModuleName;
        public IntPtr VendorAdditionalInfo;
        public uint ModuleStatus;
    }

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    public delegate uint ConstructDelegate(IntPtr optionStr, out IntPtr apiTag);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    public delegate uint DestructDelegate(IntPtr apiTag);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    public delegate uint GetModuleIdsDelegate(IntPtr apiTag, out IntPtr moduleItem);

    [UnmanagedFunctionPointer(CallingConvention.Winapi)]
    public delegate uint DestroyItemDelegate(IntPtr item);

    /// <summary>Laddar dll:en och plockar ut de exporter vi behöver.</summary>
    public static PduApi? Load(string dllPath, out string? error)
    {
        IntPtr handle;
        try
        {
            handle = NativeLibrary.Load(dllPath);
        }
        catch (Exception ex)
        {
            error = $"DLL kunde inte laddas: {ex.Message}";
            return null;
        }

        var construct = GetDelegate<ConstructDelegate>(handle, EntryConstruct, out var cErr);
        var destruct = GetDelegate<DestructDelegate>(handle, EntryDestruct, out var dErr);
        var getModuleIds = GetDelegate<GetModuleIdsDelegate>(handle, EntryGetModuleIds, out var mErr);
        var destroyItem = GetDelegate<DestroyItemDelegate>(handle, EntryDestroyItem, out var diErr);

        error = cErr ?? dErr ?? mErr ?? diErr;
        if (error is not null || construct is null || destruct is null || getModuleIds is null || destroyItem is null)
        {
            NativeLibrary.Free(handle);
            return null;
        }

        return new PduApi(handle, construct, destruct, getModuleIds, destroyItem);
    }

    private static TDelegate? GetDelegate<TDelegate>(IntPtr handle, string name, out string? error)
        where TDelegate : Delegate
    {
        error = null;
        if (!NativeLibrary.TryGetExport(handle, name, out var address))
        {
            error = $"Export '{name}' saknas i dll:en.";
            return null;
        }

        return Marshal.GetDelegateForFunctionPointer<TDelegate>(address);
    }

    /// <summary>Håller de upplockade exporterna och dll-handtaget.</summary>
    public sealed class PduApi : IDisposable
    {
        private readonly IntPtr _handle;
        private readonly ConstructDelegate _construct;
        private readonly DestructDelegate _destruct;
        private readonly GetModuleIdsDelegate _getModuleIds;
        private readonly DestroyItemDelegate _destroyItem;
        private bool _disposed;

        internal PduApi(IntPtr handle, ConstructDelegate construct, DestructDelegate destruct,
            GetModuleIdsDelegate getModuleIds, DestroyItemDelegate destroyItem)
        {
            _handle = handle;
            _construct = construct;
            _destruct = destruct;
            _getModuleIds = getModuleIds;
            _destroyItem = destroyItem;
        }

        public uint Construct(out IntPtr apiTag) => _construct(IntPtr.Zero, out apiTag);

        public uint Destruct(IntPtr apiTag) => _destruct(apiTag);

        public uint GetModuleIds(IntPtr apiTag, out IntPtr moduleItem) =>
            _getModuleIds(apiTag, out moduleItem);

        public uint DestroyItem(IntPtr item) => _destroyItem(item);

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            NativeLibrary.Free(_handle);
        }
    }
}
