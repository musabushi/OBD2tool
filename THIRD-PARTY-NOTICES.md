# Third-Party Notices

This project incorporates or adapts code from the following open-source projects under their respective licenses.

---

## kw1281test

**Source:** https://github.com/gmenounos/kw1281test
**Commit:** `1725b4fad9b616c7e8967fe9366d1929b65398ae` (tagged v1.0.15, 2026-12-16)
**License:** MIT License
**Copyright:** © 2021-2026 Greg Menounos
**Adapted Files:**
- `Blocks/SensorValue.cs` → `src/AudiAI.Core/ObdII/VagMeasuringBlockDecoder.cs` (formula table, decoding logic)
- `Tester.Kwp2000Diag.cs` → `src/AudiAI.Core/ObdII/VagMeasuringBlockDecoder.cs` (group read parsing: echo validation, 3-byte cell triples, trailing 0x25 padding trim)

### MIT License Text

```
MIT License

Copyright © 2021 Greg Menounos

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.
```

---

## License Compatibility Notes

Per `docs/research/LICENSE-COMPATIBILITY.md`, MIT-licensed code is **preferred** for use in proprietary applications with the sole condition of preserving copyright and license notices. This project complies with that requirement.

All other project dependencies (CommunityToolkit.Mvvm, Microsoft.Extensions.*, System.Text.Json, Microsoft.EntityFrameworkCore.Sqlite, xUnit, Moq, FluentAssertions) are MIT/Apache-2.0/BSD licensed and compatible.