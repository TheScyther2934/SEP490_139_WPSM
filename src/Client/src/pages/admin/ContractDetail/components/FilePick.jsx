import { useRef } from "react";
import { Button, Stack, Typography } from "@mui/material";
import UploadFileIcon from "@mui/icons-material/UploadFile";
import { FILE_ACCEPT } from "../../../../utils/files";

export const MAX_FILE = 10 * 1024 * 1024;

// One file of a payment step (signed contract, transfer screenshot): the name and size shown, over 10 MB flagged.
export default function FilePick({ id, label, file, onPick, required }) {
  const ref = useRef(null);
  return (
    <Stack direction="row" spacing={1} alignItems="center" sx={{ flexWrap: "wrap", gap: 1 }}>
      <input ref={ref} id={id} type="file" accept={FILE_ACCEPT} hidden onChange={(e) => onPick(e.target.files?.[0] ?? null)} />
      <Button variant="outlined" startIcon={<UploadFileIcon />} onClick={() => ref.current?.click()}>{label}{required ? " *" : ""}</Button>
      <Typography variant="body2" color={file && file.size > MAX_FILE ? "error" : "text.secondary"}>
        {file ? `${file.name} · ${(file.size / 1024 / 1024).toFixed(2)} MB${file.size > MAX_FILE ? " (quá 10 MB)" : ""}` : "Chưa chọn tệp"}
      </Typography>
    </Stack>
  );
}
