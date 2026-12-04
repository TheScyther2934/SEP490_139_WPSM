using Application.Persistence;
using Application.UseCases.ContractDrafts;
using Domain.Entities;
using Domain.Rules;
using Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace Infrastructure.UseCases;

public sealed class ContractDraftStore(WpsmDbContext db, IFileService files) : IContractDraftStore
{
    public Task<ContractDraft?> GetAsync(int id, CancellationToken cancellationToken = default) =>
        db.ContractDrafts.Include(d => d.Hall).Include(d => d.Slot).SingleOrDefaultAsync(d => d.ContractDraftId == id, cancellationToken);

    public void Add(ContractDraft draft) => db.ContractDrafts.Add(draft);

    public Task<bool> IsHeldByAnotherAsync(int hallId, int slotId, DateOnly eventDate, int exceptDraftId, CancellationToken cancellationToken = default) =>
        db.ContractDrafts.AnyAsync(d => d.Status == ContractDraftStatus.Issued && d.HallId == hallId && d.SlotId == slotId && d.EventDate == eventDate
            && d.ContractDraftId != exceptDraftId, cancellationToken);

    public Task<PaymentRequest?> GetOpenDepositAsync(int draftId, CancellationToken cancellationToken = default) =>
        db.PaymentRequests.SingleOrDefaultAsync(r => r.ContractDraftId == draftId && r.Status == PaymentRequestStatus.Issued, cancellationToken);

    public Task<PaymentRequest?> GetPaidUnconvertedDepositAsync(int draftId, CancellationToken cancellationToken = default) =>
        db.PaymentRequests.SingleOrDefaultAsync(r => r.ContractDraftId == draftId && r.Status == PaymentRequestStatus.Paid && r.ProjectId == null, cancellationToken);

    public void Add(PaymentRequest request) => db.PaymentRequests.Add(request);

    public void Add(PaymentEvidence evidence) => db.PaymentEvidences.Add(evidence);

    public async Task<long> NextPaymentSerialAsync(CancellationToken cancellationToken = default) =>
        await db.Database.SqlQueryRaw<long>($"SELECT nextval('\"{WpsmDbContext.PaymentCodeSerial}\"') AS \"Value\"").SingleAsync(cancellationToken);

    public async Task<string> GetPaymentCodePrefixAsync(CancellationToken cancellationToken = default) =>
        await db.SystemSettings.AsNoTracking().Where(s => s.SettingKey == "PaymentCodePrefix").Select(s => s.SettingValue).FirstOrDefaultAsync(cancellationToken)
            ?? PaymentCodePolicy.DefaultPrefix;

    public Task<StoredFileView> StoreEvidenceAsync(int projectId, UploadedFile file, int uploadedBy, CancellationToken cancellationToken = default) =>
        files.StoreAsync(projectId, "PaymentEvidence", file.FileName, file.Content, uploadedBy, cancellationToken);

    public Task<StoredFileView> StoreDraftEvidenceAsync(int draftId, UploadedFile file, int uploadedBy, CancellationToken cancellationToken = default) =>
        files.StoreForDraftAsync(draftId, "PaymentEvidence", file.FileName, file.Content, uploadedBy, cancellationToken);

    public async Task<StoredFileView?> GetSignedContractAsync(int paymentRequestId, CancellationToken cancellationToken = default) =>
        await db.PaymentEvidences.AsNoTracking()
            .Where(e => e.PaymentRequestId == paymentRequestId && e.Kind == PaymentEvidenceKinds.SignedContract).OrderByDescending(e => e.PaymentEvidenceId)
            .Select(e => new StoredFileView(e.File.FileId, e.File.Purpose, e.File.OriginalName, e.File.ContentType, e.File.SizeBytes, e.File.UploadedAt) { StorageKey = e.File.StorageKey })
            .FirstOrDefaultAsync(cancellationToken);

    public async Task AttachDraftFilesAsync(int paymentRequestId, int projectId, CancellationToken cancellationToken = default)
    {
        var fileIds = await db.PaymentEvidences.Where(e => e.PaymentRequestId == paymentRequestId).Select(e => e.FileId).ToListAsync(cancellationToken);
        var loose = await db.StoredFiles.Where(f => fileIds.Contains(f.FileId) && f.ProjectId == null).ToListAsync(cancellationToken);
        foreach (var file in loose) file.ProjectId = projectId;
    }

    public async Task<IReadOnlyList<ContractDraft>> GetIssuedHeldBeforeAsync(DateTime holdUntilBefore, CancellationToken cancellationToken = default) =>
        // A draft whose money already arrived (SePay matched it) is never expired: it waits for the signed contract.
        await db.ContractDrafts.Include(d => d.Hall).Include(d => d.Slot)
            .Where(d => d.Status == ContractDraftStatus.Issued && d.HoldUntil < holdUntilBefore
                && !db.PaymentRequests.Any(r => r.ContractDraftId == d.ContractDraftId && r.Status == PaymentRequestStatus.Paid)).OrderBy(d => d.ContractDraftId)
            .ToListAsync(cancellationToken);

    public async Task<IReadOnlyList<ContractDraft>> GetTransfersToRemindAsync(DateTime nowUtc, DateTime holdUntilBefore, CancellationToken cancellationToken = default) =>
        await db.ContractDrafts.Include(d => d.Hall).Include(d => d.Slot)
            .Where(d => d.Status == ContractDraftStatus.Issued && d.PaymentOption == DepositOptions.LaterTransfer && d.TransferRemindedAt == null
                && d.HoldUntil > nowUtc && d.HoldUntil <= holdUntilBefore
                && !db.PaymentRequests.Any(r => r.ContractDraftId == d.ContractDraftId && r.Status == PaymentRequestStatus.Paid)).OrderBy(d => d.ContractDraftId)
            .ToListAsync(cancellationToken);

    public async Task<string> GetUserNameAsync(int userId, CancellationToken cancellationToken = default) =>
        await db.Users.AsNoTracking().Where(u => u.UserId == userId).Select(u => u.FullName).FirstOrDefaultAsync(cancellationToken) ?? "";
}
