# Open-Source Automotive Libraries Evaluation

Research target: **.NET 10 / C#** compatibility for DiagCore AI.

## Evaluation Criteria

| Criterion | Weight | Notes |
|-----------|--------|-------|
| License compatibility (MIT/Apache-2.0/BSD preferred) | Critical | GPL/LGPL requires legal review |
| .NET 10 / C# portability | High | Native .NET preferred, Python → C# port effort |
| Protocol coverage (OBD-II, UDS, ISO-TP, KWP2000, TP2.0) | High | Must match project needs |
| Implementation quality | High | Tests, documentation, maintenance |
| Active maintenance | Medium | Last commit < 1 year |
| VAG-specific support | Medium | Bonus for VW/Audi implementations |
| Dependencies | Low | Fewer = easier integration |

---

## Python Libraries (Porting Candidates)

### python-OBD
| Property | Value |
|----------|-------|
| **Repo** | https://github.com/brendan-w/python-OBD |
| **License** | MIT ✅ |
| **Language** | Python 3.7+ |
| **Stars** | ~3,000 |
| **Last Commit** | 2024 |
| **Protocols** | OBD-II (Modes 01-09), ELM327/STN1110 |
| **Key Features** | Async support, PID database, command queue, OBD simulator |
| **Key Source Files** | `obd/OBDCommand.py`, `obd/OBDResponse.py`, `obd/sensors.py`, `obd/protocols.py` |
| **Portability** | High — clean OO design, PID definitions reusable |
| **Gaps** | No UDS, no ISO-TP, no KWP2000, ELM327-specific |
| **Verdict** | **Good reference for OBD-II PID definitions and scaling formulas** |

### python-udsoncan
| Property | Value |
|----------|-------|
| **Repo** | https://github.com/pierre-rouleau/udsoncan |
| **License** | MIT ✅ |
| **Language** | Python 3.7+ |
| **Stars** | ~1,000 |
| **Last Commit** | 2024 |
| **Protocols** | UDS (ISO 14229), ISO-TP (ISO 15765-2) |
| **Key Features** | Full UDS service implementation (0x10-0x85), ISO-TP stack, client/server, security access |
| **Key Source Files** | `udsoncan/services/`, `udsoncan/iso15765.py`, `udsoncan/client.py`, `udsoncan/server.py` |
| **Portability** | High — well-structured, comprehensive UDS reference |
| **Gaps** | Python-only, no KWP2000, no VAG-specific |
| **Verdict** | **Excellent reference for UDS service implementation and ISO-TP logic** |

### python-can
| Property | Value |
|----------|-------|
| **Repo** | https://github.com/python-can/python-can |
| **License** | LGPL v3 ⚠️ |
| **Language** | Python 3.7+ |
| **Stars** | ~2,000 |
| **Last Commit** | 2024 |
| **Protocols** | CAN interfaces (SocketCAN, Kvaser, PCAN, NI, Vector, etc.) |
| **Key Features** | Unified CAN interface, async, filters, listeners |
| **Portability** | Medium — interface abstraction useful, but LGPL |
| **Gaps** | No diagnostic protocols, LGPL license |
| **Verdict** | **Reference for CAN interface abstraction patterns only** |

### python-can-isotp
| Property | Value |
|----------|-------|
| **Repo** | https://github.com/pierre-rouleau/can-isotp |
| **License** | MIT ✅ |
| **Language** | Python 3.7+ |
| **Stars** | ~500 |
| **Last Commit** | 2023 |
| **Protocols** | ISO-TP (ISO 15765-2) |
| **Key Features** | Segmentation/reassembly, flow control, addressing modes (normal/extended/mixed) |
| **Key Source Files** | `isotp/params.py`, `isotp/socket.py`, `isotp/addressing.py` |
| **Portability** | High — standalone ISO-TP implementation |
| **Gaps** | Python-only |
| **Verdict** | **Excellent reference for ISO-TP state machine and flow control** |

### odxtools
| Property | Value |
|----------|-------|
| **Repo** | https://github.com/odxtools/odxtools |
| **License** | GPL-3.0 ❌ |
| **Language** | Python 3.8+ |
| **Stars** | ~300 |
| **Last Commit** | 2024 |
| **Protocols** | ODX (ISO 22901) parsing, ASAM MCD-2 D |
| **Key Features** | Full ODX 2.0.1/2.2.0 support, database conversion, diagnostic service extraction |
| **Key Source Files** | `odxtools/odxparser.py`, `odxtools/database.py` |
| **Portability** | Low — GPL, complex XML processing |
| **Gaps** | GPL license incompatible with proprietary use |
| **Verdict** | **Reference only — cannot reuse code. Use for ODX format understanding.** |

### AndrOBD
| Property | Value |
|----------|-------|
| **Repo** | https://github.com/AndrOBD/AndrOBD |
| **License** | GPL-3.0 ❌ |
| **Language** | Java/Kotlin (Android) |
| **Stars** | ~1,000 |
| **Last Commit** | 2023 |
| **Protocols** | OBD-II, UDS (partial), VAG-specific (KWP1281, TP2.0, measuring blocks) |
| **Key Features** | ELM327, VGate, OBDLink, Kiwi; VAG group support |
| **Portability** | Low — Android-specific, GPL, Java |
| **Gaps** | GPL license, Android platform |
| **Verdict** | **Reference for VAG-specific protocol implementations only** |

### OVMS (Open Vehicle Monitoring System)
| Property | Value |
|----------|-------|
| **Repo** | https://github.com/openvehicles/OVMS-Firmware3 |
| **License** | GPL-3.0 ❌ |
| **Language** | C++ (ESP32), Python (server) |
| **Stars** | ~800 |
| **Last Commit** | 2024 |
| **Protocols** | CAN, ISO-TP, UDS, OBD-II, many vehicle-specific modules (incl. VAG) |
| **Key Features** | Vehicle modules for VW e-Golf, Audi e-tron, etc.; real-time monitoring |
| **Portability** | Low — Embedded C++, GPL |
| **Gaps** | GPL license, embedded target |
| **Verdict** | **Reference for VAG vehicle module implementations only** |

---

## C# / .NET Libraries (Direct Integration Candidates)

### NuGet Packages to Investigate

| Package | Description | License | Last Update | Status |
|---------|-------------|---------|-------------|--------|
| `CANLib` / `Kvaser.CanLib` | Kvaser CAN hardware | Proprietary | - | Hardware-specific |
| `PCANBasic` | PEAK PCAN API | Proprietary | - | Hardware-specific |
| `Vector.CANoe` | Vector CANoe .NET | Proprietary | - | Hardware-specific |
| `IntrepidCS.NeoVI` | Intrepid ValueCAN/NeoVI | Proprietary | - | Hardware-specific |

> **Note**: Most .NET automotive libraries are vendor-specific hardware wrappers. No open-source pure .NET UDS/ISO-TP stack found yet.

### GitHub .NET Repositories

| Repo | Language | License | Protocols | Status |
|------|----------|---------|-----------|--------|
| `dotnet/candump` | C# | MIT | CAN logging | Research |
| `micro-ros/micro_ros_dotnet` | C# | Apache-2.0 | ROS2, DDS | Not diagnostic |
| `Wireshark/wireshark` | C | GPL-2.0 | Dissectors | Reference only |

> **Action**: Search GitHub/NuGet for "UDS", "ISO-TP", "OBD", "J2534", "SAE J1979" in C#.

---

## Protocol Dissectors (Reference Only)

### Scapy Automotive Layers
| Layer | Protocol | License |
|-------|----------|---------|
| `scapy.contrib.automotive.can` | CAN | GPL-2.0 |
| `scapy.contrib.automotive.isotp` | ISO-TP | GPL-2.0 |
| `scapy.contrib.automotive.uds` | UDS | GPL-2.0 |
| `scapy.contrib.automotive.obd` | OBD-II | GPL-2.0 |
| `scapy.contrib.automotive.kwp` | KWP2000 | GPL-2.0 |
| `scapy.contrib.automotive.doip` | DoIP | GPL-2.0 |

### Wireshark Dissectors
- CAN, ISO-TP, UDS, OBD-II, DoIP, J1939, KWP2000 — all GPL-2.0
- Use for **protocol verification and test vector generation only**

---

## Recommendations for DiagCore AI

### Immediate (Reference Only)
1. **python-udsoncan** → UDS service implementations, NRC handling, ISO-TP integration
2. **python-can-isotp** → ISO-TP state machine, flow control logic, addressing modes
3. **python-OBD** → PID definitions, scaling formulas, Mode 01/02/09 implementations
4. **AndrOBD / OVMS** → VAG-specific protocol quirks (TP2.0, measuring blocks)

### Architecture Patterns to Adopt
- **Separation of concerns**: Transport (ISO-TP) ↔ Service (UDS/OBD) ↔ Application
- **Async/await** for all I/O operations (python-OBD async pattern)
- **Test doubles** for transport layer (udsoncan's mock transport)
- **Configuration-driven** PID/DID/ECU definitions (external data files)

### License Strategy
- ✅ **MIT/Apache-2.0/BSD**: Can incorporate/adapt freely
- ⚠️ **LGPL**: Can link dynamically, but prefer MIT for simplicity
- ❌ **GPL**: Cannot incorporate. Use for reference only. Document learnings separately.

---

## Next Steps (R2 Backlog)

1. [ ] Deep-dive python-udsoncan UDS client/server code
2. [ ] Deep-dive python-can-isotp ISO-TP state machine
3. [ ] Extract PID database from python-OBD (MIT → reusable)
4. [ ] Search for C# ISO-TP/UDS implementations on GitHub
5. [ ] Evaluate porting effort for critical components
6. [ ] Document VAG-specific findings from AndrOBD/OVMS