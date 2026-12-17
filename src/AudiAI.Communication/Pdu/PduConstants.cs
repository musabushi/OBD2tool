namespace AudiAI.Communication.Pdu;

/// <summary>
/// Constants from the ISO 22900-2 D-PDU API header (pdu_api.h). Values are taken verbatim
/// from the vendor header shipped with the D-PDU API; do not guess new ones.
/// </summary>
internal static class PduConstants
{
    // Item type values (T_PDU_IT)
    internal const uint ItemTypeParam = 0x1200;
    internal const uint ItemTypeResult = 0x1300;
    internal const uint ItemTypeStatus = 0x1301;
    internal const uint ItemTypeError = 0x1302;
    internal const uint ItemTypeInfo = 0x1303;
    internal const uint ItemTypeResourceId = 0x1400;
    internal const uint ItemTypeModuleId = 0x1600;
    internal const uint ItemTypeUniqueResponseTable = 0x1700;

    // ComPrimitive types (T_PDU_COPT)
    internal const uint CoPStartComm = 0x8001;
    internal const uint CoPStopComm = 0x8002;
    internal const uint CoPSendRecv = 0x8004;

    // Status values (T_PDU_STATUS)
    internal const uint CoPStatusFinished = 0x8012;
    internal const uint CoPStatusCancelled = 0x8013;

    internal const uint CllStatusOffline = 0x8050;
    internal const uint CllStatusOnline = 0x8051;
    internal const uint CllStatusCommStarted = 0x8052;

    internal const uint ModuleStatusReady = 0x8060;
    internal const uint ModuleStatusNotReady = 0x8061;
    internal const uint ModuleStatusNotAvailable = 0x8062;
    internal const uint ModuleStatusAvailable = 0x8063;

    // Object types (T_PDU_OBJT)
    internal const uint ObjectTypeProtocol = 0x8021;
    internal const uint ObjectTypeBusType = 0x8022;
    internal const uint ObjectTypeComParam = 0x8024;
    internal const uint ObjectTypePinType = 0x8025;

    // ComParam data types
    internal const uint ComParamTypeUnum32 = 0x00000105;

    // ComParam classes (T_PDU_PC)
    internal const uint ComParamClassBusType = 5;
    internal const uint ComParamClassUniqueId = 6;

    // STATUS_NOERROR is the success value for every PDU API call (T_PDU_ERROR).
    internal const uint StatusNoError = 0x00000000;

    // Error codes used by the session (T_PDU_ERROR).
    internal const uint ErrFunctionFailed = 0x00000001;
    internal const uint ErrCommPcToVciFailed = 0x00000011;
    internal const uint ErrCllNotConnected = 0x00000040;
    internal const uint ErrCllNotStarted = 0x00000041;
    internal const uint ErrInvalidHandle = 0x00000060;
    internal const uint ErrEventQueueEmpty = 0x00000071;
    internal const uint ErrModuleNotConnected = 0x000000A3;
    internal const uint EventReceiveTimeout = 0x00000103;
    internal const uint ErrEvtLostCommToVci = 0x00000106;

    // Reserved handle/id values
    internal const uint IdUndefined = 0xFFFFFFFE;
    internal const uint HandleUndefined = 0xFFFFFFFF;

    // MDF short names used by PDUGetObjectId with the VW D-PDU API (MDF_VW.xml)
    internal const string BusTypeCan = "ISO_11898_2_DWCAN";
    internal const string ProtocolIsoTp = "ISO_15765_3_on_ISO_15765_2";
    internal const string PinTypeHigh = "HI";
    internal const string PinTypeLow = "LOW";
    internal const string ComParamCanPhysReqId = "CP_CanPhysReqId";
    internal const string ComParamCanRespUsdtId = "CP_CanRespUSDTId";

    // OBD-II request CAN id used by the J2534 configuration (engine ECU).
    internal const uint ObdRequestCanId = 0x7E0;
    internal const uint ObdResponseCanId = 0x7E8;

    // Module type id reported for the VAS6154A by PDUAPI_VW.dll (measured with the probe).
    internal const uint Vas6154ModuleTypeId = 0x000E;
}
