# Blender로 게임 모델 만들기

Blender 4.5 LTS(무료, GPL)를 화면 없이 파이썬 스크립트로 돌려서 모델을 만들고, Unity 프로젝트에 FBX로 넣습니다.
결과물(모델)은 만든 사람 소유라 상업용으로 써도 됩니다.

```bash
tools/blender/setup.sh              # /opt/blender 에 설치 (클라우드 세션은 새로 시작할 때마다 다시 실행)
tools/blender/build.sh              # models/*.py 를 모두 만들어 unity/NaeDosi/Assets/Models/Blender/ 에 저장
tools/blender/build.sh water_tank   # 하나만
/opt/blender/blender -b --factory-startup --python tools/blender/preview.py -- <모델.fbx> <미리보기.png>
```

- 게임에 들어가는 모델은 `models/roof.py`(옥상 물탱크·실외기·계단실·안테나)와 `models/trees.py`(나무 4종)입니다.
  FBX가 아니라 `Assets/Resources/Models/<이름>.bytes`로 저장되고, 게임의 `Render/ModelBank.cs`가 읽어서 기존 건물·나무 묶음에 그대로 넣습니다(그리는 횟수는 늘지 않음).
- 게임 모델 미리보기: `/opt/blender/blender -b --factory-startup --python tools/blender/preview_bank.py -- 미리보기.png roof_tank:#4f86c6 tree_round`
- 모델 하나 = `models/` 안의 스크립트 하나. 크기는 1 = 1 m, 위쪽은 +Y(Unity 기준)로 내보냅니다.
- 공통 기능(장면 비우기, 단색 재질, 합치기, 내보내기)은 `models/common.py`에 있습니다.
- 텍스처나 참고용 모델이 필요하면 Poly Haven(CC0, 무료)만 씁니다. 유료 서비스(Hyper3D Rodin 등)는 쓰지 않습니다.

## Blender MCP는?
Blender MCP는 내 컴퓨터에서 Blender 화면을 켜 두고 Claude가 그 Blender를 조작하게 해 주는 연결 도구입니다.
클라우드 세션에는 화면이 없으므로 같은 일을 위처럼 스크립트로 직접 합니다. 집 컴퓨터에서 Claude 데스크톱 앱과 Blender를 함께 쓸 때 설치하면 됩니다.
