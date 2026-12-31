import { getDocument, GlobalWorkerOptions, type PDFDocumentProxy } from 'pdfjs-dist';
import workerUrl from 'pdfjs-dist/build/pdf.worker.min.mjs?url';
import { useEffect, useRef, useState } from 'react';
import type { Box, Citation } from '@/api/referrals';
import { Skeleton } from '@/components/ui/skeleton';

GlobalWorkerOptions.workerSrc = workerUrl;

const percent = (fraction: number) => `${fraction * 100}%`;

export default function LetterPdf({ url, highlight }: { url: string; highlight?: Citation }) {
  const [document, setDocument] = useState<PDFDocumentProxy>();
  const [failed, setFailed] = useState(false);

  useEffect(() => {
    let active = true;
    const task = getDocument({ url });
    task.promise.then(
      (loaded) => active && setDocument(loaded),
      () => active && setFailed(true),
    );
    return () => {
      active = false;
      void task.destroy();
    };
  }, [url]);

  if (failed) {
    return <p role="alert">The PDF could not be shown.</p>;
  }

  if (!document) {
    return <Skeleton className="h-96 w-full" aria-label="Loading the PDF" />;
  }

  return Array.from({ length: document.numPages }, (_, index) => (
    <PdfPage
      key={index}
      document={document}
      number={index + 1}
      boxes={highlight?.boxes.filter((box) => box.page === index + 1) ?? []}
    />
  ));
}

function PdfPage(props: { document: PDFDocumentProxy; number: number; boxes: Box[] }) {
  const { document, number, boxes } = props;
  const canvas = useRef<HTMLCanvasElement>(null);
  const firstBox = useRef<HTMLDivElement>(null);

  useEffect(() => {
    let cancel = () => {};
    let active = true;
    void document
      .getPage(number)
      .then((page) => {
        if (!active || !canvas.current) return;
        // Drawn at twice the size so text stays sharp when scaled to the panel.
        const viewport = page.getViewport({ scale: 2 });
        canvas.current.width = viewport.width;
        canvas.current.height = viewport.height;
        const task = page.render({ canvas: canvas.current, viewport });
        cancel = () => task.cancel();
        return task.promise;
      })
      // Rejects when the page is closed while drawing, which is expected.
      .catch(() => {});
    return () => {
      active = false;
      cancel();
    };
  }, [document, number]);

  useEffect(() => {
    firstBox.current?.scrollIntoView({ block: 'nearest' });
  }, [boxes]);

  return (
    <div className="relative mb-4 border">
      <canvas
        ref={canvas}
        className="block w-full"
        role="img"
        aria-label={`Letter page ${number}`}
      />
      {boxes.map((box, index) => (
        <div
          key={box.start}
          ref={index === 0 ? firstBox : undefined}
          data-testid="pdf-highlight"
          className="absolute bg-yellow-300/50 mix-blend-multiply"
          style={{
            left: percent(box.x),
            top: percent(box.y),
            width: percent(box.width),
            height: percent(box.height),
          }}
        />
      ))}
    </div>
  );
}
