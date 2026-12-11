import { memo, useCallback, useMemo, useState } from "react";
import { Box, Button, Dialog, Stack, Typography } from "@mui/material";
import PhotoCard from "../../../../components/PhotoCard";
import { dateTimeVi } from "../../../../utils/format";

const BATCH_SIZE = 24;

// Grid of proof photos tagged with the task; rendered in batches to avoid decoding dozens of images at once. Empty → MSG01.
export default memo(function PhotoGallery({ photos }) {
  const [open, setOpen] = useState(null);
  const [limit, setLimit] = useState(BATCH_SIZE);

  const visiblePhotos = useMemo(() => photos.slice(0, limit), [photos, limit]);
  const hasMore = photos.length > limit;
  const closeViewer = useCallback(() => setOpen(null), []);
  const showMore = useCallback(() => setLimit((prev) => prev + BATCH_SIZE), []);

  if (!photos.length)
    return <Typography color="text.secondary" sx={{ py: 4, textAlign: "center" }}>Ảnh sẽ xuất hiện tại đây khi Ban điều phối tải lên hình ảnh thực tế.</Typography>;
  return (
    <>
      <Box id="photoGallery" sx={{ display: "grid", gap: 2, gridTemplateColumns: "repeat(auto-fill, minmax(240px, 1fr))" }}>
        {visiblePhotos.map((p) => (
          <Box key={p.photoId} onClick={() => setOpen(p)} sx={{ cursor: "zoom-in" }}>
            <PhotoCard photo={p} height={220} title={p.taskName} subtitle={`${p.uploaderName} · ${dateTimeVi(p.uploadedAt)}`} />
          </Box>
        ))}
      </Box>
      {hasMore && (
        <Stack direction="row" sx={{ justifyContent: "center", mt: 3 }}>
          <Button variant="outlined" onClick={showMore}>
            Xem thêm ảnh ({photos.length - limit} ảnh còn lại)
          </Button>
        </Stack>
      )}
      <Dialog open={!!open} onClose={closeViewer} maxWidth="lg">
        {open && <Box component="img" decoding="async" src={open.imageUrl} alt={open.taskName} sx={{ maxWidth: "100%", maxHeight: "85vh", display: "block" }} />}
      </Dialog>
    </>
  );
});
