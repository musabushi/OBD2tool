using System;
using System.Runtime.InteropServices;

namespace AudiAI.Communication.Pdu;

/// <summary>
/// ISO 22900-2 structures used by the D-PDU API. Layouts are copied field-for-field from
/// the vendor header <c>pdu_api.h</c>; Marshal computes the native padding.
/// </summary>
internal static class PduStructs
{
    [StructLayout(LayoutKind.Sequential)]
    internal struct ModuleItem
    {
        public uint ItemType;
        public uint NumEntries;
        public IntPtr ModuleData;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ModuleData
    {
        public uint ModuleTypeId;
        public uint HMod;
        public IntPtr VendorModuleName;
        public IntPtr VendorAdditionalInfo;
        public uint ModuleStatus;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PinData
    {
        public uint DlCPinNumber;
        public uint DlCPinTypeId;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ResourceData
    {
        public uint BusTypeId;
        public uint ProtocolId;
        public uint NumPinData;
        public IntPtr DlCPinData;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ResourceIdItem
    {
        public uint ItemType;
        public uint NumModules;
        public IntPtr ModuleResources;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ResourceIdItemData
    {
        public uint HMod;
        public uint NumIds;
        public IntPtr ResourceIds;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct PduFlagData
    {
        public uint NumFlagBytes;
        public IntPtr FlagData;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ExpectedResponseData
    {
        public uint ResponseType;
        public uint AcceptanceId;
        public uint NumMaskPatternBytes;
        public IntPtr MaskData;
        public IntPtr PatternData;
        public uint NumUniqueRespIds;
        public IntPtr UniqueRespIds;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ComPrimitiveControlData
    {
        public uint Time;
        public int NumSendCycles;
        public int NumReceiveCycles;
        public uint TempParamUpdate;
        public PduFlagData TxFlag;
        public uint NumPossibleExpectedResponses;
        public IntPtr ExpectedResponseArray;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ParamItem
    {
        public uint ItemType;
        public uint ComParamId;
        public uint ComParamDataType;
        public uint ComParamClass;
        public IntPtr ComParamData;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct UniqueResponseTable
    {
        public uint ItemType;
        public uint NumEntries;
        public IntPtr Entries;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct UniqueResponseEntry
    {
        public uint UniqueRespIdentifier;
        public uint NumParamItems;
        public IntPtr Parameters;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct EventItem
    {
        public uint ItemType;
        public uint HCop;
        public IntPtr CoPTag;
        public uint Timestamp;
        public IntPtr Data;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ResultData
    {
        public PduFlagData RxFlag;
        public uint UniqueRespIdentifier;
        public uint AcceptanceId;
        public PduFlagData TimestampFlags;
        public uint TxMsgDoneTimestamp;
        public uint StartMsgTimestamp;
        public IntPtr ExtraInfo;
        public uint NumDataBytes;
        public IntPtr DataBytes;
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct ErrorData
    {
        public uint ErrorCodeId;
        public uint ExtraErrorInfoId;
    }
}
