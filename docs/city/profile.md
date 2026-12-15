# 내 도시 더 크게: 프로파일링 (2026-12-15)

## 재는 방법
- 웹: 주소 끝에 `?prof` (배속 바꾸기 `?prof=1`~`4`). 데모 도시(`Resources/Cities/demo`)가 바로 돌고, 3초마다 구간별 평균/최대(ms)가 화면 아래와 콘솔에 나옴
  - `&low` 낮은 화질, `&noshadow` 해 그림자 끔
- 시뮬레이션만: `Unity -batchmode -nographics -projectPath . -executeMethod CityProfile.Run -logFile prof.log` → `PROF` 줄
- 구간은 `Prof.Begin/End` (Unity Profiler에도 `City.*` 표시로 보임)

## 결과 (데모 도시: 인구 약 7,800, 건물 573, 차 35~190대, 3배속)
| 구간 | 편집기(Mono) | 웹(wasm, 서버 CPU) |
|---|---|---|
| 시뮬레이션 전체 | 1.2~1.6ms | 1.7~3.0ms |
| └ 교통(stepTraffic) | 1.0~1.3ms | 1.0~2.0ms |
| └ 하루 계산(stepDay, 1.2초마다) | 평균 0.2ms, 최대 19~194ms | 최대 7ms |
| 건물 갱신(BuildingView) | — | 평균 1~7ms, 최대 12~20ms |
| 땅 다시 칠하기(1초마다) | — | 최대 5~7.5ms |
| 사람 | — | 1.1~1.5ms |
| 그리기 호출 준비(Draw) | — | 1.0ms, 인스턴싱 묶음 31~33개 |
| C# 합계 | — | 프레임당 4~13ms |

- GC: 편집기에서 1분에 작은 수거 150번 안팎. 매 프레임 새 리스트·사전·배열·MaterialPropertyBlock을 만듦
  (VehicleView/PeopleView/MeshKit.Instances.Set, Traffic의 장면 묶기와 LINQ 정렬, 길찾기의 Dictionary)
- 튀는 곳: 주차 갱신(처음 185ms), 땅 갱신 9~13ms, 건물 새로 짓기 최대 20ms
- GPU: 서버에는 GPU가 없어 소프트웨어 그래픽(SwiftShader)이라 절대값은 의미 없음. 상대 비교만:
  그림자를 끄면 약 25~30% 줄고, 낮은 화질 + 그림자 끔이면 약 절반

## 결론과 고칠 순서 (효과 큰 순)
1. GC 줄이기: Instances.Set의 배열·속성 블록 재사용, 차·사람 리스트 재사용, 교통 LINQ 정렬 없애기 → 끊김(튐) 감소
2. 건물 갱신 나누기: 한 프레임에 다시 만드는 덩어리 수 제한 → 최대 20ms 튐 감소
3. 휴대폰 기본: 그림자 1단·낮은 해상도 유지, 멀리서 볼 때 그림자 끄기
4. 하루 계산의 큰 일(주차·땅 갱신)을 여러 프레임에 나누기
- Rust/C++로 옮기기는 효과가 작음 (C# 코드 합계가 프레임 16.6ms 안). 블록 모양 단순화는 GPU 측정 뒤 결정
