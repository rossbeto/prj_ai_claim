import { fileProblems, MAX_FILE_BYTES } from './files';

const file = (name: string, size = 10) => new File([new Uint8Array(size)], name);

describe('fileProblems', () => {
  it('accepts up to five PDF or TXT files', () => {
    expect(fileProblems([file('a.pdf'), file('b.TXT'), file('c.pdf'), file('d.pdf'), file('e.pdf')])).toEqual([]);
  });

  it('refuses a sixth file, other types, empty and large files', () => {
    const problems = fileProblems([file('a.pdf'), file('b.pdf'), file('c.pdf'), file('d.pdf'), file('e.docx'), file('f.pdf', 0)]);
    expect(problems).toEqual(['at most 5 files', 'e.docx: only PDF or TXT', 'f.pdf: empty']);
    expect(fileProblems([file('big.pdf', MAX_FILE_BYTES + 1)])).toEqual(['big.pdf: larger than 10 MB']);
  });
});
