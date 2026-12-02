# 내 도시 더 크게 — 30초 트레일러 (Remotion)

```bash
npm install
node clips.mjs <게임 플레이 녹화.mp4>   # 1920x1200 녹화에서 장면 6개를 public/에 잘라 냄
npm run studio                          # 미리 보며 고치기
npm run render                          # out/trailer.mp4
```

장면, 자막, 길이는 `src/Trailer.tsx`의 `SHOTS`에서 고칩니다. 잘라 낸 영상과 결과물은 크기 때문에 저장소에 넣지 않습니다.
