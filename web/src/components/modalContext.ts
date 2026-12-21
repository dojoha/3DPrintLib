import { createContext } from 'react';

/** Lets a form inside a dialog show the close button next to its own submit button. */
export const ModalClose = createContext<(() => void) | null>(null);
