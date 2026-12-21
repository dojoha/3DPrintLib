import { useTranslation } from 'react-i18next';
import { ModalClose } from '../components/modalContext';
import { type ReactNode, useEffect, useId, useRef } from 'react';

export default function Modal({
  title,
  onClose,
  closeInForm = false,
  children,
}: {
  title: string;
  onClose: () => void;
  /** A form inside shows the close button next to its own button; then there is no extra row. */
  closeInForm?: boolean;
  children: ReactNode;
}) {
  const dialog = useRef<HTMLDialogElement>(null);
  const id = useId();
  const { t } = useTranslation();

  useEffect(() => {
    const element = dialog.current!;
    // The test environment has no showModal.
    if (element.showModal) element.showModal();
    else element.setAttribute('open', '');
  }, []);

  return (
    <dialog ref={dialog} className="modal" aria-labelledby={id} onClose={onClose}>
      <h2 id={id}>{title}</h2>
      <ModalClose.Provider value={closeInForm ? onClose : null}>{children}</ModalClose.Provider>
      {!closeInForm && (
        <p>
          <button type="button" onClick={onClose}>
            {t('common.close')}
          </button>
        </p>
      )}
    </dialog>
  );
}
