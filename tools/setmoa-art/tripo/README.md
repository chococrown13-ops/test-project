# Tripo 모델 → UI 아이콘

1. Tripo Studio MCP로 모델을 만든다 (스마트메시 Nexus v2, quad=false면 GLB).
2. Tripo GLB는 meshopt 압축이라 Blender가 못 연다. 먼저 푼다:
   `node unpack.mjs in.glb out.glb` (필요: `npm i @gltf-transform/core@4.1.1 @gltf-transform/extensions@4.1.1 meshoptimizer@0.22.0`)
3. 렌더: `/opt/blender/blender -b -P render_icon.py -- out.glb icon.png 256 25`
   (크기, 좌우 회전 각도). 배경은 투명, 모델에 딱 맞게 잘라 준다.
