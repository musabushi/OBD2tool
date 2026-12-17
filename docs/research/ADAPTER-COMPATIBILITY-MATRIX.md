# Adapter compatibility matrix

## Documented host transports

These entries describe variants found in source material. Firmware support, Windows interoperability and vehicle-side protocol behavior remain separate checks for the exact adapter.

| Adapter or variant | Manufacturer documentation or current evidence | Qualification status |
|---|---|---|
| Konnwei KW902 | Manufacturer manual index includes a BLE setup guide. An older Konnwei catalog mirrored by a third party explicitly lists a Bluetooth Classic SPP variant. Konnwei lists a separate Wi-Fi variant. | Exact unit and its endpoint unknown. [Manual index](https://www.konnwei.com/capabilities/User-Manual.html) · [BLE guide](https://www.konnwei.com/upload/English%20manual%20Bluetooth%205_0%281%29.pdf#page=1) · [Older catalog](https://manuals.plus/m/7bb43799ad54cc6e8772854f31f9b8708e25f7ed8dc1f62cbf2cd039f7c7ad3e.pdf#page=32) · [Wi-Fi listing](https://konnwei.com/product/index110.html) |
| Konnwei KW903 | Manufacturer manual index includes the BLE guide. The older catalog lists a Bluetooth 3.0 variant. Konnwei lists a separate Wi-Fi variant. | Exact unit and its endpoint unknown. [Manual index](https://www.konnwei.com/capabilities/User-Manual.html) · [Older catalog](https://manuals.plus/m/7bb43799ad54cc6e8772854f31f9b8708e25f7ed8dc1f62cbf2cd039f7c7ad3e.pdf#page=37) · [Wi-Fi listing](https://www.konnwei.com/product/index115.html) |
| Konnwei KW904 | Sources reviewed leave the variant and transport unresolved. | Unconfirmed |
| Konnwei USB serial | The reviewed evidence establishes no USB serial or CDC variant of KW902, KW903 or KW904. | Unconfirmed |
| OBDLink LX and MX+ | Bluetooth Classic (v3.0 in the manufacturer comparison). | Documented comparison devices. [OBDLink connection types](https://support.obdlink.com/support/solutions/articles/43000713351) |
| OBDLink CX | Bluetooth LE. | Documented comparison device. [OBDLink CX notes](https://support.obdlink.com/support/solutions/articles/43000746707-obdlink-cx-adapter-notes) |
| OBDLink EX | Wired USB. | Documented comparison device. [OBDLink connection types](https://support.obdlink.com/support/solutions/articles/43000713351) |
| Vgate iCar Pro | Separate Bluetooth 3.0, BLE 4.0 and Wi-Fi listings. | Manufacturer lists variants. [Vgate iCar catalog](https://vgatemall.com/products/i-1/) |
| Vgate vLinker FS and MC | Vgate lists separate USB and Bluetooth FS variants and describes a Bluetooth 3.0 MC. | Compare exact SKUs and firmware before assigning profiles or chipset capabilities. [Vgate download center](https://www.vgatemall.com/downloadcenter) · [Vgate MC FAQ](https://www.vgatemall.com/faq/?page=4) |

A generic ELM327 product name leaves chipset, firmware and host features unconfirmed.

## Qualification criteria

| Claim | Evidence required |
|---|---|
| Windows host path | Identify the exact unit and observe its RFCOMM Serial Port service, GATT endpoint roles, vendor-documented TCP endpoint, or USB serial endpoint. Follow the [identification procedure](BLUETOOTH-OBD-ADAPTERS.md). |
| ELM327-compatible interpreter | Adapter-local `AT I` exchange with `>` prompt. Record the reported firmware and qualify each required command separately. [ELM327 reference](ELM327-REFERENCE.md) |
| STN extensions | Match the known STN device and firmware to the official command manual. [STN reference](STN-REFERENCE.md) |
| ISO-TP reception and correlation | A separately authorized test on the selected vehicle path with explicit source and complete validated payload. Keep host transport evidence distinct from the ISO 15765 vehicle path. [R6 quality report](R6-QUALITY-REPORT.md) |
| VAG protocol or ECU support | Separate protocol and vehicle evidence. A generic OBD-II exchange provides no qualification for TP1.6, TP2.0, KWP1281 or any other ECU service. [Protocol research](PROTOCOL-RESEARCH.md#vw-tp16-and-tp20) |

The target is the user's confirmed adapter. The four candidate host transports are Bluetooth Classic SPP, BLE GATT, Wi-Fi TCP and USB serial. The first implementation takes one confirmed path. Product badges, pairing state, the model family and an ELM327 version banner are insufficient to select it.
