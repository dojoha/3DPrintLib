import { type ReactNode, useEffect, useId, useRef } from 'react';

export default function Modal({
  title,
  onClose,
  children,
}: {
  title: string;
  onClose: () => void;
  children: ReactNode;
}) {
  const dialog = useRef<HTMLDialogElement>(null);
  const id = useId();

  useEffect(() => {
    const element = dialog.current!;
    // The test environment has no showModal.
    if (element.showModal) element.showModal();
    else element.setAttribute('open', '');
  }, []);

  return (
    <dialog ref={dialog} aria-labelledby={id} onClose={onClose}>
      <h2 id={id}>{title}</h2>
      {children}
      <p>
        <button type="button" onClick={onClose}>
          Schließen
        </button>
      </p>
    </dialog>
  );
}
