import { ReactNode, useState } from "react";
import {
  CourseDocument,
  deleteCourseDocument,
  DocumentTarget,
  documentLabel,
} from "../../api/courseDocuments";
import { DocumentUpload } from "../DocumentUpload";
import { ClipIcon, FileIcon } from '../icons'
import { buttonClass } from '../ui'

/** Documents filed under one chapter. Same limit as the server. */
export const MAX_CHAPTER_DOCUMENTS = 5;

/**
 * The teacher's course filed under a chapter: the list, « Ajouter un support » and « Retirer ». Paul builds every course
 * on the chapter on it. Documents joined to one course only are listed, not removable here.
 */
export function ChapterSupports({
  documents,
  target,
  onChange,
  compact = false,
  before,
  after,
}: {
  documents: CourseDocument[];
  target: DocumentTarget;
  onChange: (documents: CourseDocument[]) => void;
  /** Just the list and the button, without the explanations. */
  compact?: boolean;
  /** Buttons on the same line, before and after « Ajouter un support ». */
  before?: ReactNode;
  after?: ReactNode;
}) {
  const [error, setError] = useState<string | null>(null);
  const filed = documents.filter((d) => d.filed);

  const remove = async (d: CourseDocument) => {
    setError(null);
    try {
      await deleteCourseDocument(d.id);
      onChange(documents.filter((x) => x.id !== d.id));
    } catch {
      setError("Le support n’a pas pu être retiré.");
    }
  };

  return (
    <div>
      {documents.length > 0 ? (
        <ul className="space-y-1 text-sm text-slate-700">
          {documents.map((d) => (
            <li key={d.id} className="flex items-center justify-between gap-3">
              <span className="flex min-w-0 items-center gap-1.5" title={d.preview}>
                <FileIcon size={15} className="shrink-0 text-slate-500" />
                <span className="truncate">{documentLabel(d)}</span>
              </span>
              {d.filed && (
                <button
                  type="button"
                  onClick={() => remove(d)}
                  className="shrink-0 text-note text-slate-500 underline hover:text-red-700"
                >
                  Retirer
                </button>
              )}
            </li>
          ))}
        </ul>
      ) : compact ? null : (
        <p className="text-sm text-slate-500">
          Aucun support pour l’instant : Paul fera le cours à partir du
          programme.
        </p>
      )}
      <div className="mt-2 flex flex-wrap items-center gap-3">
        {before}
        <DocumentUpload
          target={target}
          disabled={filed.length >= MAX_CHAPTER_DOCUMENTS}
          onError={setError}
          onUploaded={(d) => onChange([...documents, d])}
          busyLabel="Lecture du fichier…"
          className={buttonClass('secondary', 'sm')}
        >
          <ClipIcon size={15} className="mr-1.5 inline align-[-2px]" />
          {compact ? "Ajouter un support de cours" : "Ajouter un support"}
        </DocumentUpload>
        {after}
      </div>
      {!compact && (
        <p className="mt-1 text-xs text-slate-500">
          PDF, Word, texte ou photo des pages : Paul s’en sert comme base pour
          ses cours sur ce chapitre.
        </p>
      )}
      {error && (
        <p className="mt-1 text-note text-red-700" role="alert">
          {error}
        </p>
      )}
    </div>
  );
}
