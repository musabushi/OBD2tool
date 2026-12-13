---
name: diagnostic-quality-assurance
description: Validera diagnostikprotokoll, testvektorer, regressioner, simulatorer, testdubblar och bevisnivå för verifierad fordonskommunikation.
---

# diagnostic-quality-assurance

1. Översätt ändringen till en observerbar egenskap vid rätt gräns. En wire-vektor, native API-dubbel och simulator svarar på olika frågor. Låt förväntade byte komma från en källa utanför implementationen.
2. Täck det som kan ge falskt resultat. Välj relevanta fall ur fel ECU, svar för fel tjänst, fel längd, negativt svar, uteblivet svar och partiella data. Verifiera att ett tillstånds- eller transportfel inte räknas som godkänd läsning.
3. Kontrollera att xUnit-fall faktiskt utför avsedda assertions. Använd separata härledbara utdata och verifiera att loggar samt rapporter stannar i testmiljön.
4. Använd [verifieringsnivåerna](../../../docs/knowledge-base/hardware-validation.md) och [säkerhetsreglerna](../../../docs/knowledge-base/diagnostic-safety.md) för krav på bevis och tillstånd.
