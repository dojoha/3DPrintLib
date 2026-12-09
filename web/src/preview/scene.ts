import i18n from '../i18n';
import * as THREE from 'three';
import { OrbitControls } from 'three/addons/controls/OrbitControls.js';
import { ThreeMFLoader } from 'three/addons/loaders/3MFLoader.js';
import { STLLoader } from 'three/addons/loaders/STLLoader.js';
import type { ModelFormat } from '../library/types';

export type View = 'iso' | 'front' | 'side' | 'top';

// Printing models use Z as the vertical axis.
const directions: Record<View, [number, number, number]> = {
  iso: [1, -1, 0.8],
  front: [0, -1, 0],
  side: [1, 0, 0],
  top: [0, -0.001, 1],
};

function material() {
  return new THREE.MeshStandardMaterial({ color: 0xbfdcff, roughness: 0.6, metalness: 0.1 });
}

export function parseModel(data: ArrayBuffer, format: ModelFormat): THREE.Object3D {
  if (format === 'Stl') {
    const geometry = new STLLoader().parse(data);
    geometry.computeVertexNormals();
    return new THREE.Mesh(geometry, material());
  }
  return new ThreeMFLoader().parse(data);
}

function createStage(model: THREE.Object3D) {
  const scene = new THREE.Scene();
  scene.add(model, new THREE.HemisphereLight(0xffffff, 0x444444, 2));
  const light = new THREE.DirectionalLight(0xffffff, 1.5);
  light.position.set(1, -2, 3);
  scene.add(light);

  const box = new THREE.Box3().setFromObject(model);
  const center = box.getCenter(new THREE.Vector3());
  const radius = Math.max(box.getSize(new THREE.Vector3()).length() / 2, 1);
  const camera = new THREE.PerspectiveCamera(35, 1, radius / 100, radius * 100);
  camera.up.set(0, 0, 1);

  const look = (view: View) => {
    const distance = (radius / Math.sin(THREE.MathUtils.degToRad(camera.fov / 2))) * 1.1;
    camera.position
      .set(...directions[view])
      .normalize()
      .multiplyScalar(distance)
      .add(center);
    camera.lookAt(center);
  };
  look('iso');
  return { scene, camera, center, look };
}

function dispose(model: THREE.Object3D) {
  model.traverse((node) => {
    if (node instanceof THREE.Mesh) {
      node.geometry.dispose();
      for (const m of [node.material].flat()) m.dispose();
    }
  });
}

export interface Viewer {
  setView: (view: View) => void;
  zoom: (factor: number) => void;
  rotate: (radians: number) => void;
  dispose: () => void;
}

export function createViewer(
  container: HTMLElement,
  data: ArrayBuffer,
  format: ModelFormat,
): Viewer {
  const model = parseModel(data, format);
  const { scene, camera, center, look } = createStage(model);
  const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
  renderer.setPixelRatio(window.devicePixelRatio);
  container.replaceChildren(renderer.domElement);

  const controls = new OrbitControls(camera, renderer.domElement);
  controls.target.copy(center);
  const render = () => renderer.render(scene, camera);
  controls.addEventListener('change', render);

  const resize = () => {
    const width = container.clientWidth || 600;
    const height = container.clientHeight || 400;
    renderer.setSize(width, height, false);
    camera.aspect = width / height;
    camera.updateProjectionMatrix();
    render();
  };
  const observer = new ResizeObserver(resize);
  observer.observe(container);
  resize();

  const update = (change: () => void) => {
    change();
    controls.update();
    render();
  };

  return {
    setView: (view) => update(() => look(view)),
    zoom: (factor) => update(() => camera.position.sub(center).multiplyScalar(factor).add(center)),
    rotate: (radians) =>
      update(() => camera.position.sub(center).applyAxisAngle(camera.up, radians).add(center)),
    dispose: () => {
      observer.disconnect();
      controls.dispose();
      dispose(model);
      renderer.dispose();
      renderer.forceContextLoss();
      container.replaceChildren();
    },
  };
}

/** Renders a model off screen into a square PNG. */
export async function renderThumbnail(data: ArrayBuffer, format: ModelFormat): Promise<Blob> {
  const model = parseModel(data, format);
  const { scene, camera } = createStage(model);
  const renderer = new THREE.WebGLRenderer({ antialias: true, alpha: true });
  try {
    renderer.setSize(384, 384, false);
    renderer.render(scene, camera);
    return await new Promise<Blob>((resolve, reject) =>
      renderer.domElement.toBlob(
        (blob) => (blob ? resolve(blob) : reject(new Error(i18n.t('viewer.noImage')))),
        'image/png',
      ),
    );
  } finally {
    dispose(model);
    renderer.dispose();
    renderer.forceContextLoss();
  }
}
