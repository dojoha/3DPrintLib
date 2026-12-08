import { useEffect, useRef } from 'react';

/** Loads the next batch as soon as it scrolls into view; the button works without scrolling. */
export default function LoadMore({ onLoad }: { onLoad: () => void }) {
  const button = useRef<HTMLButtonElement>(null);

  useEffect(() => {
    if (!('IntersectionObserver' in window)) return;
    const observer = new IntersectionObserver((entries) => {
      if (!entries.some((e) => e.isIntersecting)) return;
      observer.disconnect();
      onLoad();
    });
    observer.observe(button.current!);
    return () => observer.disconnect();
  }, [onLoad]);

  return (
    <button ref={button} type="button" onClick={onLoad}>
      Mehr laden
    </button>
  );
}
