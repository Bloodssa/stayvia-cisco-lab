using db1.Entities.Dto;
using db1.Entities.Enums;
using db1.Helpers;
using db1.Services.Interfaces;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using System.Globalization;
using System.Text;

namespace stayv.Services;

/// <summary>
/// Generates PDF and CSV byte arrays for every admin report.
/// Lives in stayv (not Core) so it may reference ASP.NET helpers freely.
/// CSV is hand-written (no extra library needed).
/// </summary>
public sealed class ReportExportService(
    IStayService staySvc,
    IRoomService roomSvc,
    IUserService userSvc,
    TimeProvider clock)
{
    // ─── shared helpers ───────────────────────────────────────────────────────

    private static string Money(decimal v) => $"₱{v:N2}";
    private static string Dt(DateOnly d) => d.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);
    private static string Dt(DateTime d) => d.ToString("MMM d, yyyy", CultureInfo.InvariantCulture);

    private DateOnly Today => HotelTime.Today(clock);

    // ─── PDF helpers ──────────────────────────────────────────────────────────

    private static void PdfHeader(IContainer c, string title, string subtitle)
        => c.Column(col =>
        {
            col.Item().Text(title).FontSize(18).Bold();
            col.Item().Text(subtitle).FontSize(10).FontColor(Colors.Grey.Medium);
            col.Item().PaddingTop(4).LineHorizontal(1).LineColor(Colors.Grey.Lighten2);
        });

    private static void PdfFooter(IContainer c)
        => c.AlignRight().Text(x =>
        {
            x.Span("Page ").FontSize(9).FontColor(Colors.Grey.Medium);
            x.CurrentPageNumber().FontSize(9).FontColor(Colors.Grey.Medium);
            x.Span(" / ").FontSize(9).FontColor(Colors.Grey.Medium);
            x.TotalPages().FontSize(9).FontColor(Colors.Grey.Medium);
        });

    // ─── CSV helper ───────────────────────────────────────────────────────────

    private static byte[] BuildCsv(IEnumerable<string[]> rows, string[] headers)
    {
        var sb = new StringBuilder();
        sb.AppendLine(CsvRow(headers));
        foreach (var row in rows)
            sb.AppendLine(CsvRow(row));
        return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true).GetBytes(sb.ToString());
    }

    private static string CsvRow(string[] cells)
        => string.Join(",", cells.Select(c => $"\"{c.Replace("\"", "\"\"")}\""));

    // ─── 1. REVENUE ───────────────────────────────────────────────────────────

    public async Task<byte[]> RevenueAsPdfAsync(DateOnly? from, DateOnly? to)
    {
        var rows = await GetRevenueRows(from, to);
        string range = RangeLabel(from, to);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(2, Unit.Centimetre);
                page.Header().Element(c => PdfHeader(c, "Revenue by Room Type", $"Generated {Dt(Today)} · {range}"));
                page.Content().PaddingTop(16).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(3);
                        cols.RelativeColumn(1);
                        cols.RelativeColumn(1);
                        cols.RelativeColumn(1.5f);
                    });

                    static void Th(IContainer c, string text) =>
                        c.Background(Colors.Grey.Lighten3).Padding(6)
                         .Text(text).Bold().FontSize(10);

                    table.Header(h =>
                    {
                        h.Cell().Element(c => Th(c, "Room Type"));
                        h.Cell().Element(c => Th(c, "Bookings"));
                        h.Cell().Element(c => Th(c, "Nights sold"));
                        h.Cell().Element(c => Th(c, "Revenue"));
                    });

                    bool alt = false;
                    foreach (var r in rows)
                    {
                        string bg = alt ? Colors.Grey.Lighten5 : Colors.White;
                        alt = !alt;
                        table.Cell().Background(bg).Padding(6).Text(r.RoomTypeName).FontSize(10);
                        table.Cell().Background(bg).Padding(6).AlignRight().Text(r.Bookings.ToString()).FontSize(10);
                        table.Cell().Background(bg).Padding(6).AlignRight().Text(r.Nights.ToString()).FontSize(10);
                        table.Cell().Background(bg).Padding(6).AlignRight().Text(Money(r.Revenue)).Bold().FontSize(10);
                    }

                    table.Cell().ColumnSpan(3).Padding(6).AlignRight().Text("Total").Bold().FontSize(10);
                    table.Cell().Padding(6).AlignRight().Text(Money(rows.Sum(r => r.Revenue))).Bold().FontSize(10);
                });
                page.Footer().Element(PdfFooter);
            });
        }).GeneratePdf();
    }

    public async Task<byte[]> RevenueAsCsvAsync(DateOnly? from, DateOnly? to)
    {
        var rows = await GetRevenueRows(from, to);
        return BuildCsv(
            rows.Select(r => new[] { r.RoomTypeName, r.Bookings.ToString(), r.Nights.ToString(), r.Revenue.ToString("F2") }),
            ["Room Type", "Bookings", "Nights Sold", "Revenue"]);
    }

    private async Task<IReadOnlyList<RoomTypeRevenueItem>> GetRevenueRows(DateOnly? from, DateOnly? to)
    {
        var res = await staySvc.GetRevenueByRoomTypeAsync(from, to);
        return res.Success && res.Value is not null ? res.Value : [];
    }

    private static string RangeLabel(DateOnly? from, DateOnly? to)
    {
        if (from is null && to is null) return "All time";
        if (from is not null && to is not null) return $"{Dt(from.Value)} – {Dt(to.Value)}";
        if (from is not null) return $"From {Dt(from.Value)}";
        return $"Up to {Dt(to!.Value)}";
    }

    // ─── 2. OCCUPANCY ─────────────────────────────────────────────────────────

    public async Task<byte[]> OccupancyAsPdfAsync(DateOnly date)
    {
        var (rooms, occupied) = await GetOccupancyData(date);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(2, Unit.Centimetre);
                page.Header().Element(c => PdfHeader(c, "Daily Occupancy Report", $"Snapshot for {Dt(date)}"));
                page.Content().PaddingTop(16).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.RelativeColumn(1);
                        cols.RelativeColumn(2);
                        cols.ConstantColumn(60);
                        cols.RelativeColumn(2.5f);
                        cols.RelativeColumn(1.5f);
                    });

                    static void Th(IContainer c, string text) =>
                        c.Background(Colors.Grey.Lighten3).Padding(6)
                         .Text(text).Bold().FontSize(10);

                    table.Header(h =>
                    {
                        h.Cell().Element(c => Th(c, "Room"));
                        h.Cell().Element(c => Th(c, "Type"));
                        h.Cell().Element(c => Th(c, "Floor"));
                        h.Cell().Element(c => Th(c, "Guest"));
                        h.Cell().Element(c => Th(c, "Status"));
                    });

                    bool alt = false;
                    foreach (var rm in rooms.OrderBy(r => r.RoomNumber))
                    {
                        var activeRes = occupied.FirstOrDefault(r => r.RoomId == rm.RoomId);
                        string bg = alt ? Colors.Grey.Lighten5 : Colors.White;
                        alt = !alt;
                        string status = activeRes is not null ? RoomStatuses.Occupied : rm.Status;

                        table.Cell().Background(bg).Padding(6).Text($"Room {rm.RoomNumber}").Bold().FontSize(10);
                        table.Cell().Background(bg).Padding(6).Text(rm.RoomTypeName).FontSize(10);
                        table.Cell().Background(bg).Padding(6).AlignRight().Text(rm.FloorNumber.ToString()).FontSize(10);
                        table.Cell().Background(bg).Padding(6).Text(activeRes?.GuestName ?? "—").FontSize(10);
                        table.Cell().Background(bg).Padding(6).Text(status).FontSize(10);
                    }
                });
                page.Footer().Element(PdfFooter);
            });
        }).GeneratePdf();
    }

    public async Task<byte[]> OccupancyAsCsvAsync(DateOnly date)
    {
        var (rooms, occupied) = await GetOccupancyData(date);
        return BuildCsv(
            rooms.OrderBy(r => r.RoomNumber).Select(rm =>
            {
                var res = occupied.FirstOrDefault(r => r.RoomId == rm.RoomId);
                return new[] { $"Room {rm.RoomNumber}", rm.RoomTypeName, rm.FloorNumber.ToString(), res?.GuestName ?? "", res is not null ? RoomStatuses.Occupied : rm.Status };
            }),
            ["Room", "Type", "Floor", "Guest", "Status"]);
    }

    private async Task<(IReadOnlyList<RoomListItem> rooms, IReadOnlyList<ReservationRowDto> occupied)> GetOccupancyData(DateOnly date)
    {
        var roomsTask = roomSvc.GetAllAsync();
        var occTask = staySvc.GetOccupiedOnDateAsync(date);
        await Task.WhenAll(roomsTask, occTask);

        IReadOnlyList<RoomListItem> rooms = roomsTask.Result.Success && roomsTask.Result.Value is not null
            ? roomsTask.Result.Value : [];
        IReadOnlyList<ReservationRowDto> occupied = occTask.Result.Success && occTask.Result.Value is not null
            ? occTask.Result.Value : [];

        return (rooms, occupied);
    }

    // ─── 3. UPCOMING ──────────────────────────────────────────────────────────

    public async Task<byte[]> UpcomingAsPdfAsync(DateOnly from, DateOnly to)
    {
        var rows = await GetUpcomingRows(from, to);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(2, Unit.Centimetre);
                page.Header().Element(c => PdfHeader(c, "Upcoming Check-ins / Check-outs",
                    $"{Dt(from)} – {Dt(to)} · {rows.Count} movements"));
                page.Content().PaddingTop(16).Table(table =>
                {
                    table.ColumnsDefinition(cols =>
                    {
                        cols.ConstantColumn(70);
                        cols.RelativeColumn(2.5f);
                        cols.RelativeColumn(1);
                        cols.RelativeColumn(1.5f);
                        cols.RelativeColumn(1.5f);
                        cols.RelativeColumn(1.5f);
                    });

                    static void Th(IContainer c, string text) =>
                        c.Background(Colors.Grey.Lighten3).Padding(6)
                         .Text(text).Bold().FontSize(10);

                    table.Header(h =>
                    {
                        h.Cell().Element(c => Th(c, "Res #"));
                        h.Cell().Element(c => Th(c, "Guest"));
                        h.Cell().Element(c => Th(c, "Room"));
                        h.Cell().Element(c => Th(c, "Check-in"));
                        h.Cell().Element(c => Th(c, "Check-out"));
                        h.Cell().Element(c => Th(c, "Status"));
                    });

                    bool alt = false;
                    foreach (var r in rows)
                    {
                        string bg = alt ? Colors.Grey.Lighten5 : Colors.White;
                        alt = !alt;
                        table.Cell().Background(bg).Padding(6).Text($"#{r.ReservationId}").Bold().FontSize(10);
                        table.Cell().Background(bg).Padding(6).Text(r.GuestName).FontSize(10);
                        table.Cell().Background(bg).Padding(6).Text($"Room {r.RoomNumber}").FontSize(10);
                        table.Cell().Background(bg).Padding(6).Text(Dt(r.CheckInDate)).FontSize(10);
                        table.Cell().Background(bg).Padding(6).Text(Dt(r.CheckOutDate)).FontSize(10);
                        table.Cell().Background(bg).Padding(6).Text(r.Status).FontSize(10);
                    }
                });
                page.Footer().Element(PdfFooter);
            });
        }).GeneratePdf();
    }

    public async Task<byte[]> UpcomingAsCsvAsync(DateOnly from, DateOnly to)
    {
        var rows = await GetUpcomingRows(from, to);
        return BuildCsv(
            rows.Select(r => new[]
            {
                r.ReservationId.ToString(), r.GuestName, $"Room {r.RoomNumber}",
                r.CheckInDate.ToString("yyyy-MM-dd"), r.CheckOutDate.ToString("yyyy-MM-dd"), r.Status
            }),
            ["Res #", "Guest", "Room", "Check-in", "Check-out", "Status"]);
    }

    private async Task<IReadOnlyList<ReservationRowDto>> GetUpcomingRows(DateOnly from, DateOnly to)
    {
        var arrTask = staySvc.GetArrivalsAsync(from, to);
        var depTask = staySvc.GetDeparturesAsync(from, to);
        await Task.WhenAll(arrTask, depTask);

        var combined = new Dictionary<long, ReservationRowDto>();
        if (arrTask.Result.Success && arrTask.Result.Value is not null)
            foreach (var r in arrTask.Result.Value) combined[r.ReservationId] = r;
        if (depTask.Result.Success && depTask.Result.Value is not null)
            foreach (var r in depTask.Result.Value) combined[r.ReservationId] = r;

        return combined.Values.OrderBy(r => r.CheckInDate).ToList();
    }

    // ─── 4. BILLING ───────────────────────────────────────────────────────────

    public Task<byte[]> BillingAsPdfAsync(long reservationId)
        => BillingAsPdfAsync(reservationId, 0, "all");

    public async Task<byte[]> BillingAsPdfAsync(long reservationId, long guestId, string? period)
    {
        if (reservationId > 0)
            return await SingleReservationBillingPdfAsync(reservationId);

        var (guestLabel, rows) = await GetFilteredReservationsAsync(guestId, period);
        string subtitle = $"{guestLabel} · {PeriodLabel(period)} · {rows.Count} reservation(s)";
        decimal totalCharges = rows.Where(r => r.Status != ReservationStatuses.Cancelled).Sum(r => r.GrandTotal);
        decimal totalPaid = rows.Sum(r => r.AmountPaid);
        decimal totalBalance = rows.Where(r => r.Status != ReservationStatuses.Cancelled).Sum(r => Math.Max(0m, r.Balance));

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(2, Unit.Centimetre);
                page.Header().Element(c => PdfHeader(c, "Reservation / Billing Summary", subtitle));
                page.Content().PaddingTop(16).Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        void Card(RowDescriptor rw, string label, string value)
                            => rw.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2)
                                 .Padding(10).Column(c =>
                                 {
                                     c.Item().Text(label).FontSize(9).FontColor(Colors.Grey.Medium);
                                     c.Item().Text(value).FontSize(13).Bold();
                                 });

                        Card(row, "Reservations", rows.Count.ToString());
                        Card(row, "Total Charges", Money(totalCharges));
                        Card(row, "Total Paid", Money(totalPaid));
                        Card(row, "Balance Due", Money(totalBalance));
                    });

                    col.Item().PaddingTop(16).Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(60);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(1);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(1.2f);
                            cols.RelativeColumn(1.3f);
                            cols.RelativeColumn(1.3f);
                            cols.RelativeColumn(1.3f);
                        });

                        static void Th(IContainer c, string text) =>
                            c.Background(Colors.Grey.Lighten3).Padding(6)
                             .Text(text).Bold().FontSize(10);

                        table.Header(h =>
                        {
                            h.Cell().Element(c => Th(c, "Res #"));
                            h.Cell().Element(c => Th(c, "Guest"));
                            h.Cell().Element(c => Th(c, "Room"));
                            h.Cell().Element(c => Th(c, "Stay dates"));
                            h.Cell().Element(c => Th(c, "Status"));
                            h.Cell().Element(c => Th(c, "Total"));
                            h.Cell().Element(c => Th(c, "Paid"));
                            h.Cell().Element(c => Th(c, "Balance"));
                        });

                        if (rows.Count == 0)
                        {
                            table.Cell().ColumnSpan(8).Padding(8)
                                 .Text("No reservations found for this filter.").FontSize(10).FontColor(Colors.Grey.Medium);
                        }
                        else
                        {
                            bool alt = false;
                            foreach (var r in rows)
                            {
                                string bg = alt ? Colors.Grey.Lighten5 : Colors.White;
                                alt = !alt;
                                table.Cell().Background(bg).Padding(6).Text($"#{r.ReservationId}").Bold().FontSize(9.5f);
                                table.Cell().Background(bg).Padding(6).Text(r.GuestName).FontSize(9.5f);
                                table.Cell().Background(bg).Padding(6).Text($"Room {r.RoomNumber}").FontSize(9.5f);
                                table.Cell().Background(bg).Padding(6).Text($"{Dt(r.CheckInDate)} – {Dt(r.CheckOutDate)}").FontSize(9.5f);
                                table.Cell().Background(bg).Padding(6).Text(r.Status).FontSize(9.5f);
                                table.Cell().Background(bg).Padding(6).AlignRight().Text(Money(r.GrandTotal)).FontSize(9.5f);
                                table.Cell().Background(bg).Padding(6).AlignRight().Text(Money(r.AmountPaid)).FontSize(9.5f);
                                table.Cell().Background(bg).Padding(6).AlignRight().Text(Money(Math.Max(0m, r.Balance))).FontSize(9.5f);
                            }
                        }
                    });
                });
                page.Footer().Element(PdfFooter);
            });
        }).GeneratePdf();
    }

    private async Task<byte[]> SingleReservationBillingPdfAsync(long reservationId)
    {
        var bill = await GetBill(reservationId);
        if (bill is null)
            return SimplePdf("Billing Statement", "Reservation not found.");

        var r = bill.Reservation;

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(2, Unit.Centimetre);
                page.Header().Element(c => PdfHeader(c, $"Billing Statement — Reservation #{r.ReservationId}",
                    $"Guest: {r.GuestName} · Room {r.RoomNumber} · {r.Nights} night(s)"));

                page.Content().PaddingTop(16).Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        void Card(RowDescriptor rw, string label, string value)
                            => rw.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2)
                                 .Padding(10).Column(c =>
                                 {
                                     c.Item().Text(label).FontSize(9).FontColor(Colors.Grey.Medium);
                                     c.Item().Text(value).FontSize(13).Bold();
                                 });

                        Card(row, "Room Charges", Money(bill.RoomCharges));
                        Card(row, "Add-ons", Money(bill.ApprovedAddOns));
                        Card(row, "Grand Total", Money(bill.GrandTotal));
                        Card(row, "Total Paid", Money(bill.TotalPaid));
                        Card(row, "Balance Due", Money(Math.Max(0m, bill.Balance)));
                    });

                    col.Item().PaddingTop(16).Text("Payments").Bold().FontSize(12);
                    col.Item().PaddingTop(8).Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.RelativeColumn(1.5f);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(1.5f);
                        });

                        static void Th(IContainer c, string text) =>
                            c.Background(Colors.Grey.Lighten3).Padding(6)
                             .Text(text).Bold().FontSize(10);

                        table.Header(h =>
                        {
                            h.Cell().Element(c => Th(c, "Date"));
                            h.Cell().Element(c => Th(c, "Type"));
                            h.Cell().Element(c => Th(c, "Method"));
                            h.Cell().Element(c => Th(c, "Amount"));
                        });

                        if (bill.Payments.Count == 0)
                        {
                            table.Cell().ColumnSpan(4).Padding(8)
                                 .Text("No payments recorded.").FontSize(10).FontColor(Colors.Grey.Medium);
                        }
                        else
                        {
                            bool alt = false;
                            foreach (var p in bill.Payments)
                            {
                                string bg = alt ? Colors.Grey.Lighten5 : Colors.White;
                                alt = !alt;
                                table.Cell().Background(bg).Padding(6).Text(Dt(p.PaymentDate)).FontSize(10);
                                table.Cell().Background(bg).Padding(6).Text(p.PaymentName).FontSize(10);
                                table.Cell().Background(bg).Padding(6).Text(p.PaymentMethod).FontSize(10);
                                table.Cell().Background(bg).Padding(6).AlignRight().Text(Money(p.AmountPaid)).FontSize(10);
                            }
                        }
                    });

                    if (bill.AddOns.Count > 0)
                    {
                        col.Item().PaddingTop(16).Text("Add-on Services").Bold().FontSize(12);
                        col.Item().PaddingTop(8).Table(table =>
                        {
                            table.ColumnsDefinition(cols =>
                            {
                                cols.RelativeColumn(3);
                                cols.ConstantColumn(60);
                                cols.RelativeColumn(1.5f);
                                cols.RelativeColumn(1.5f);
                            });

                            static void Th(IContainer c, string text) =>
                                c.Background(Colors.Grey.Lighten3).Padding(6)
                                 .Text(text).Bold().FontSize(10);

                            table.Header(h =>
                            {
                                h.Cell().Element(c => Th(c, "Service"));
                                h.Cell().Element(c => Th(c, "Qty"));
                                h.Cell().Element(c => Th(c, "Unit price"));
                                h.Cell().Element(c => Th(c, "Subtotal"));
                            });

                            bool alt = false;
                            foreach (var a in bill.AddOns)
                            {
                                string bg = alt ? Colors.Grey.Lighten5 : Colors.White;
                                alt = !alt;
                                table.Cell().Background(bg).Padding(6).Text(a.ServiceName).FontSize(10);
                                table.Cell().Background(bg).Padding(6).AlignRight().Text(a.Quantity.ToString()).FontSize(10);
                                table.Cell().Background(bg).Padding(6).AlignRight().Text(Money(a.UnitPrice)).FontSize(10);
                                table.Cell().Background(bg).Padding(6).AlignRight().Text(Money(a.Subtotal)).FontSize(10);
                            }
                        });
                    }
                });
                page.Footer().Element(PdfFooter);
            });
        }).GeneratePdf();
    }

    public Task<byte[]> BillingAsCsvAsync(long reservationId)
        => BillingAsCsvAsync(reservationId, 0, "all");

    public async Task<byte[]> BillingAsCsvAsync(long reservationId, long guestId, string? period)
    {
        if (reservationId <= 0)
        {
            var (_, rows) = await GetFilteredReservationsAsync(guestId, period);
            return BuildCsv(
                rows.Select(r => new[]
                {
                    r.ReservationId.ToString(), r.GuestName, $"Room {r.RoomNumber}",
                    r.CheckInDate.ToString("yyyy-MM-dd"), r.CheckOutDate.ToString("yyyy-MM-dd"),
                    r.Status, r.GrandTotal.ToString("F2"), r.AmountPaid.ToString("F2"),
                    Math.Max(0m, r.Balance).ToString("F2")
                }),
                ["Res #", "Guest", "Room", "Check-in", "Check-out", "Status", "Total", "Paid", "Balance"]);
        }

        var bill = await GetBill(reservationId);
        if (bill is null) return BuildCsv([], ["No data"]);

        var r = bill.Reservation;
        return BuildCsv(
            bill.Payments.Select(p => new[]
            {
                r.ReservationId.ToString(), r.GuestName, $"Room {r.RoomNumber}", r.Nights.ToString(),
                r.GrandTotal.ToString("F2"), p.PaymentName, p.PaymentMethod,
                p.PaymentDate.ToString("yyyy-MM-dd"), p.AmountPaid.ToString("F2")
            }),
            ["Res #", "Guest", "Room", "Nights", "Grand Total", "Payment Type", "Method", "Date", "Amount Paid"]);
    }

    private async Task<ReservationBill?> GetBill(long reservationId)
    {
        var res = await staySvc.GetBillAsync(reservationId);
        return res.Success ? res.Value : null;
    }

    // ─── 5. GUEST HISTORY ─────────────────────────────────────────────────────

    public Task<byte[]> GuestHistoryAsPdfAsync(long guestId)
        => GuestHistoryAsPdfAsync(guestId, "all");

    public async Task<byte[]> GuestHistoryAsPdfAsync(long guestId, string? period)
    {
        var (guestLabel, reservations) = await GetFilteredReservationsAsync(guestId, period);
        string subtitle = $"{guestLabel} · {PeriodLabel(period)}";

        decimal totalBilled = reservations.Where(r => r.Status != ReservationStatuses.Cancelled).Sum(r => r.GrandTotal);
        decimal totalPaid = reservations.Sum(r => r.AmountPaid);

        return Document.Create(container =>
        {
            container.Page(page =>
            {
                page.Size(PageSizes.A4.Landscape());
                page.Margin(2, Unit.Centimetre);
                page.Header().Element(c => PdfHeader(c, "Guest Transaction History", subtitle));
                page.Content().PaddingTop(16).Column(col =>
                {
                    col.Item().Row(row =>
                    {
                        void Card(RowDescriptor rw, string label, string value)
                            => rw.RelativeItem().Border(1).BorderColor(Colors.Grey.Lighten2)
                                 .Padding(10).Column(c =>
                                 {
                                     c.Item().Text(label).FontSize(9).FontColor(Colors.Grey.Medium);
                                     c.Item().Text(value).FontSize(13).Bold();
                                 });

                        Card(row, "Reservations", reservations.Count.ToString());
                        Card(row, "Total Billed", Money(totalBilled));
                        Card(row, "Total Paid", Money(totalPaid));
                        Card(row, "Outstanding", Money(Math.Max(0m, totalBilled - totalPaid)));
                    });

                    col.Item().PaddingTop(16).Table(table =>
                    {
                        table.ColumnsDefinition(cols =>
                        {
                            cols.ConstantColumn(65);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(1);
                            cols.RelativeColumn(2);
                            cols.RelativeColumn(1.2f);
                            cols.RelativeColumn(1.3f);
                            cols.RelativeColumn(1.3f);
                        });

                        static void Th(IContainer c, string text) =>
                            c.Background(Colors.Grey.Lighten3).Padding(6)
                             .Text(text).Bold().FontSize(10);

                        table.Header(h =>
                        {
                            h.Cell().Element(c => Th(c, "Res #"));
                            h.Cell().Element(c => Th(c, "Guest"));
                            h.Cell().Element(c => Th(c, "Room"));
                            h.Cell().Element(c => Th(c, "Stay dates"));
                            h.Cell().Element(c => Th(c, "Status"));
                            h.Cell().Element(c => Th(c, "Total"));
                            h.Cell().Element(c => Th(c, "Paid"));
                        });

                        if (reservations.Count == 0)
                        {
                            table.Cell().ColumnSpan(7).Padding(8)
                                 .Text("No transactions found for this filter.").FontSize(10).FontColor(Colors.Grey.Medium);
                        }
                        else
                        {
                            bool alt = false;
                            foreach (var r in reservations)
                            {
                                string bg = alt ? Colors.Grey.Lighten5 : Colors.White;
                                alt = !alt;
                                table.Cell().Background(bg).Padding(6).Text($"#{r.ReservationId}").Bold().FontSize(9.5f);
                                table.Cell().Background(bg).Padding(6).Text(r.GuestName).FontSize(9.5f);
                                table.Cell().Background(bg).Padding(6).Text($"Room {r.RoomNumber}").FontSize(9.5f);
                                table.Cell().Background(bg).Padding(6).Text($"{Dt(r.CheckInDate)} – {Dt(r.CheckOutDate)}").FontSize(9.5f);
                                table.Cell().Background(bg).Padding(6).Text(r.Status).FontSize(9.5f);
                                table.Cell().Background(bg).Padding(6).AlignRight().Text(Money(r.GrandTotal)).FontSize(9.5f);
                                table.Cell().Background(bg).Padding(6).AlignRight().Text(Money(r.AmountPaid)).FontSize(9.5f);
                            }
                        }
                    });
                });
                page.Footer().Element(PdfFooter);
            });
        }).GeneratePdf();
    }

    public Task<byte[]> GuestHistoryAsCsvAsync(long guestId)
        => GuestHistoryAsCsvAsync(guestId, "all");

    public async Task<byte[]> GuestHistoryAsCsvAsync(long guestId, string? period)
    {
        var (_, reservations) = await GetFilteredReservationsAsync(guestId, period);
        return BuildCsv(
            reservations.Select(r => new[]
            {
                r.ReservationId.ToString(), r.GuestName, $"Room {r.RoomNumber}",
                r.CheckInDate.ToString("yyyy-MM-dd"), r.CheckOutDate.ToString("yyyy-MM-dd"),
                r.Status, r.GrandTotal.ToString("F2"), r.AmountPaid.ToString("F2"), r.Balance.ToString("F2")
            }),
            ["Res #", "Guest", "Room", "Check-in", "Check-out", "Status", "Grand Total", "Amount Paid", "Balance"]);
    }

    private async Task<(string guestLabel, IReadOnlyList<ReservationRowDto> reservations)> GetFilteredReservationsAsync(long guestId, string? period)
    {
        var usersTask = userSvc.GetAllAsync();
        var resTask = staySvc.SearchAsync(new ReservationQuery(Page: 1, PageSize: 500));
        await Task.WhenAll(usersTask, resTask);

        string guestLabel = "All guests";
        if (guestId > 0)
        {
            UserListItem? guest = usersTask.Result.Success && usersTask.Result.Value is not null
                ? usersTask.Result.Value.FirstOrDefault(u => u.UserId == guestId)
                : null;
            guestLabel = guest is not null ? $"{guest.FullName} ({guest.Email})" : $"Guest #{guestId}";
        }

        DateOnly? cutoff = PeriodCutoff(period, HotelTime.Today(clock));

        IReadOnlyList<ReservationRowDto> reservations = [];
        if (resTask.Result.Success && resTask.Result.Value is not null)
        {
            reservations = resTask.Result.Value.Items
                .Where(r => (guestId <= 0 || r.UserId == guestId)
                         && (!cutoff.HasValue || r.CheckInDate >= cutoff.Value))
                .OrderByDescending(r => r.CheckInDate)
                .ToList();
        }

        return (guestLabel, reservations);
    }

    private static DateOnly? PeriodCutoff(string? period, DateOnly today) => period?.ToLowerInvariant() switch
    {
        "1w" => today.AddDays(-7),
        "6m" => today.AddMonths(-6),
        "1y" => today.AddYears(-1),
        _ => null
    };

    private static string PeriodLabel(string? period) => period?.ToLowerInvariant() switch
    {
        "1w" => "Last 1 week",
        "6m" => "Last 6 months",
        "1y" => "Last 1 year",
        _ => "All time"
    };

    // ─── private helpers ──────────────────────────────────────────────────────

    private static byte[] SimplePdf(string title, string message)
        => Document.Create(c => c.Page(p =>
        {
            p.Size(PageSizes.A4);
            p.Margin(2, Unit.Centimetre);
            p.Content().Column(col =>
            {
                col.Item().Text(title).Bold().FontSize(16);
                col.Item().PaddingTop(8).Text(message).FontSize(12);
            });
        })).GeneratePdf();
}
