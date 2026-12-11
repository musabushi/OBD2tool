using AudiAI.Core.Abstractions;
using AudiAI.Core.Models;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace AudiAI.Reporting;

/// <summary>PDF report generator using QuestPDF.</summary>
public sealed class PdfReportGenerator : IReportGenerator
{
    static PdfReportGenerator()
    {
        // Set QuestPDF license to Community for non-commercial use
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public async Task<ReportResult> GenerateAsync(ReportRequest request, string outputPath, CancellationToken cancellationToken = default)
    {
        try
        {
            var vehicle = request.Vehicle;
            var document = Document.Create(container =>
            {
                container.Page(page =>
                {
                    page.Size(PageSizes.A4);
                    page.Margin(2, Unit.Centimetre);
                    page.PageColor(Colors.White);
                    page.DefaultTextStyle(x => x.FontSize(11).FontFamily(Fonts.Arial));

                    page.Header()
                        .Text(request.Title)
                        .SemiBold().FontSize(20).FontColor(Colors.Blue.Darken3);

                    page.Content()
                        .Column(column =>
                        {
                            column.Spacing(10);

                            // Vehicle info
                            column.Item().Text($"Fordon: {vehicle.Manufacturer} {vehicle.Model} ({vehicle.ModelYear})")
                                .SemiBold().FontSize(14);
                            column.Item().Text($"Motor: {vehicle.Engine} {vehicle.EngineCode}");
                            column.Item().Text($"Bränsle: {vehicle.FuelType}, Växellåda: {vehicle.Transmission}");
                            if (!string.IsNullOrWhiteSpace(vehicle.Vin))
                            {
                                column.Item().Text($"VIN: {vehicle.Vin}");
                            }
                            // Notes property doesn't exist on VehicleProfile - removed

                            // DTC table
                            if (request.Dtcs.Count > 0)
                            {
                                column.Item().Text("Felkoder").SemiBold().FontSize(14);
                                column.Item().Table(table =>
                                {
                                    table.ColumnsDefinition(columns =>
                                    {
                                        columns.RelativeColumn();
                                        columns.RelativeColumn();
                                        columns.RelativeColumn();
                                    });

                                    table.Header(header =>
                                    {
                                        header.Cell().Text("Kod").SemiBold();
                                        header.Cell().Text("Status").SemiBold();
                                        header.Cell().Text("Beskrivning").SemiBold();
                                    });

                                    foreach (var dtc in request.Dtcs)
                                    {
                                        table.Cell().Text(dtc.Code);
                                        table.Cell().Text(dtc.Status.ToString());
                                        table.Cell().Text(dtc.Description);
                                    }
                                });
                            }
                            else
                            {
                                column.Item().Text("Inga felkoder rapporterade.");
                            }

                            // Measurements table
                            if (request.Measurements.Count > 0)
                            {
                                column.Item().Text("Mätvärden").SemiBold().FontSize(14);
                                column.Item().Table(table =>
                                {
                                    table.ColumnsDefinition(columns =>
                                    {
                                        columns.RelativeColumn();
                                        columns.RelativeColumn();
                                        columns.RelativeColumn();
                                        columns.RelativeColumn();
                                    });

                                    table.Header(header =>
                                    {
                                        header.Cell().Text("Sensor").SemiBold();
                                        header.Cell().Text("Värde").SemiBold();
                                        header.Cell().Text("Enhet").SemiBold();
                                        header.Cell().Text("Tid").SemiBold();
                                    });

                                    foreach (var m in request.Measurements.Take(50))
                                    {
                                        table.Cell().Text(m.Key);
                                        table.Cell().Text(m.Value.ToString("F2"));
                                        table.Cell().Text(m.Unit);
                                        table.Cell().Text(m.RecordedUtc.ToString("HH:mm:ss"));
                                    }
                                });
                            }
                            else
                            {
                                column.Item().Text("Inga mätvärden sparade.");
                            }

                            // AI Summary
                            if (!string.IsNullOrWhiteSpace(request.AiSummary))
                            {
                                column.Item().Text("AI-analys").SemiBold().FontSize(14);
                                column.Item().Text(request.AiSummary);
                            }
                        });

                    page.Footer()
                        .AlignCenter()
                        .Text(x =>
                        {
                            x.Span("Genererad av OBD2tool Professional - ");
                            x.CurrentPageNumber();
                        });
                });
            });

            await Task.Run(() => document.GeneratePdf(outputPath), cancellationToken);
            return new ReportResult(true, "PDF genererad framgångsrikt.", outputPath);
        }
        catch (Exception ex)
        {
            return new ReportResult(false, $"Fel vid PDF-generering: {ex.Message}");
        }
    }
}
