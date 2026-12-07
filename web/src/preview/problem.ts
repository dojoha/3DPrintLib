function hasWebGL() {
  try {
    const canvas = document.createElement('canvas');
    // three.js needs version 2; some virtual machines only offer version 1.
    return !!canvas.getContext('webgl2');
  } catch {
    return false;
  }
}

/** Says why a preview could not be produced. The details also go to the browser console. */
export function describeProblem(error: unknown): string {
  console.error('3D preview failed', error);
  if (!hasWebGL()) {
    return 'Dein Browser stellt kein WebGL 2 bereit. Prüfe, ob die Hardwarebeschleunigung eingeschaltet ist.';
  }
  return error instanceof Error ? error.message : String(error);
}
