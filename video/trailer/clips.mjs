// Cuts the trailer's clips out of a gameplay recording (1920x1200, from the game's FrameGrab recorder):
//   node clips.mjs path/to/city-gameplay.mp4
import { execFileSync } from "node:child_process";
const src = process.argv[2];
if (!src) { console.error("usage: node clips.mjs <gameplay.mp4>"); process.exit(1); }
const clips = { roads: [4.5, 11], zones: [11, 19], grow: [19, 31], civic: [31, 38], wide: [38, 46], real: [46.3, 50] };
for (const [name, [a, b]] of Object.entries(clips)) {
  execFileSync("ffmpeg", ["-v", "error", "-y", "-ss", String(a), "-i", src, "-t", String(b - a), "-an",
    "-vf", "crop=1731:974:94:56,scale=1920:1080:flags=lanczos", "-c:v", "libx264", "-crf", "16", "-preset", "medium", "-pix_fmt", "yuv420p", `public/${name}.mp4`]);
  console.log("public/" + name + ".mp4");
}
