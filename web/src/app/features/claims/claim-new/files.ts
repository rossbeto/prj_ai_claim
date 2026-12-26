export const MAX_FILES = 5;
export const MAX_FILE_BYTES = 10 * 1024 * 1024;
const ALLOWED = ['.pdf', '.txt'];

/** The same limits as the API (UploadSettings), checked before upload so the user sees them at once. */
export function fileProblems(files: readonly File[]): string[] {
  const problems: string[] = [];
  if (files.length > MAX_FILES) problems.push(`at most ${MAX_FILES} files`);
  for (const f of files) {
    if (!ALLOWED.some((ext) => f.name.toLowerCase().endsWith(ext))) problems.push(`${f.name}: only PDF or TXT`);
    if (f.size > MAX_FILE_BYTES) problems.push(`${f.name}: larger than 10 MB`);
    if (f.size === 0) problems.push(`${f.name}: empty`);
  }
  return problems;
}
