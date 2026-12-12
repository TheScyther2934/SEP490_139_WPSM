using System.Text;
using Application.Persistence;
using Domain.Services;

namespace Infrastructure.Pdf;

/// <summary>Renders the Vietnamese final settlement receipt PDF via QuestPDF (full Unicode diacritics).</summary>
public static class SettlementReceiptPdf
{
    private static readonly QuestPdfGenerator Generator = new();

    public static byte[] Render(FinalSettlementReceiptPdfModel model)
    {
        var issueVn = VietnamTime.ConvertUtcToVietnam(model.IssueDate);
        var facts = new (string Label, string Value)[]
        {
            ("Số biên nhận", model.ReceiptNumber),
            ("Mã sự kiện", model.ProjectCode),
            ("Ngày phát hành", $"{issueVn:dd/MM/yyyy HH:mm} (UTC+7)"),
            ("Cặp đôi", model.CoupleName),
            ("Email", model.CustomerEmail),
            ("Điện thoại", model.CustomerPhone),
            ("Ngày cưới", $"{model.EventDate:dd/MM/yyyy}"),
            ("Sảnh tiệc", model.HallName),
        };

        var summaryRows = new IReadOnlyList<string>[]
        {
            ["Hợp đồng sau điều chỉnh", $"{model.BaseContractValue:N0} VND"],
            ["Hợp đồng phát sinh đã xác nhận", $"{model.ConfirmedAddonTotal:N0} VND"],
            ["Tổng giá trị phải thanh toán", $"{model.CurrentProjectTotal:N0} VND"],
            ["Tổng số tiền đã thanh toán", $"{model.TotalAmountPaid:N0} VND"],
            ["Còn lại", $"{model.FinalBalance:N0} VND — ĐÃ TẤT TOÁN"],
        };

        var paymentRows = model.Payments.Select(p => (IReadOnlyList<string>)
        [
            p.Type,
            p.Date.HasValue ? p.Date.Value.ToString("dd/MM/yyyy") : "—",
            FormatMethod(p.Method),
            $"{p.Amount:N0} VND",
            string.IsNullOrWhiteSpace(p.RecordedBy) ? "Ban quản lý" : p.RecordedBy,
        ]).ToList();

        var doc = new PdfDocumentModel(
            Title: "BIÊN NHẬN QUYẾT TOÁN HỢP ĐỒNG",
            Subtitle: "Trung tâm Tổ chức và Quản lý Sự kiện Tiệc cưới WPSM · Final Settlement Receipt",
            Facts: facts,
            Tables:
            [
                new PdfTable("Tổng kết tài chính", ["Hạng mục tài chính", "Số tiền"], summaryRows),
                new PdfTable("Lịch sử thanh toán", ["Đợt thanh toán", "Ngày thu", "Phương thức", "Số tiền", "Người thu"], paymentRows),
            ],
            Notes:
            [
                "Xác nhận quyết toán hợp đồng: Ban quản lý WPSM xác nhận hợp đồng trên đã hoàn tất đầy đủ nghĩa vụ thanh toán.",
                "Trạng thái sự kiện: Đã tất toán (SETTLED) — Không còn vướng mắc tài chính.",
                $"Đại diện Ban quản lý: {model.IssuingManagerName}",
            ]);

        return Generator.Render(doc);
    }

    public static bool IsLegacyAsciiReceipt(byte[]? content)
    {
        if (content is null || content.Length == 0 || content.Length >= 65536) return false;
        var text = Encoding.ASCII.GetString(content);
        return text.Contains("BIEN NHAN QUYET TOAN HOP DONG", StringComparison.Ordinal)
            && text.Contains("/BaseFont /Helvetica", StringComparison.Ordinal);
    }

    private static string FormatMethod(string? method) => method switch
    {
        "Cash" => "Tiền mặt",
        "Bank" => "Chuyển khoản",
        _ => string.IsNullOrWhiteSpace(method) ? "—" : method,
    };
}
