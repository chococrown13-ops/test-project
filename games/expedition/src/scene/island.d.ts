export const VIEW_W: number;
export const VIEW_H: number;
export const LAMP: number;
export interface SceneLight { x: number; y: number; kind: 'post' | 'carried' | 'jelly' }
export interface SceneState { tiles: string[][]; lit: Set<string>; lights: SceneLight[]; t: number }
export interface Board { bx: number; by: number; tw: number; th: number }
export function startIsland(canvas: HTMLCanvasElement, board: Board, tiles: string[][], read: () => SceneState): Promise<unknown>;
