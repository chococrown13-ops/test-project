// ?prof: 화면 왼쪽 아래에 프레임 시간(평균·p95·최대)과 그리기 개수. 콘솔에도 3초마다 PROF| 한 줄 (브라우저 시험에서 읽음).
// 클라우드에는 GPU가 없어서 여기 숫자는 상대 비교용. 실제 부드러움은 사용자 기기에서 ?prof로 봄.
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace HandCity
{
    public class Prof
    {
        readonly List<float> ms = new();
        readonly TextMeshProUGUI label;
        float t; int spikes;
        public System.Func<string> Extra;

        public Prof(Transform ui)
        {
            var box = Ui.Box(ui, 0, 0, 560, 74, new Color(0, 0, 0, .55f), true, "prof");
            box.anchorMin = box.anchorMax = box.pivot = Vector2.zero; box.anchoredPosition = new Vector2(14, 290);   // 도구 막대·도움말 위
            label = Ui.Text(box, "", 12, 6, 540, 64, 18, Color.white);
        }

        public void Tick(float dt)
        {
            float m = dt * 1000; ms.Add(m); if (m > 50) spikes++;
            t += dt; if (t < 3) return;
            ms.Sort(); float avg = 0; foreach (var x in ms) avg += x; avg /= ms.Count;
            float p95 = ms[Mathf.Min(ms.Count - 1, (int)(ms.Count * .95f))], max = ms[^1];
            string s = $"PROF|fps {1000 / avg:0.0}|avg {avg:0.0}ms|p95 {p95:0.0}|max {max:0.0}|spikes>50ms {spikes}|{Extra?.Invoke()}";
            Debug.Log(s); label.text = s.Replace("|", "  ");
            ms.Clear(); t = 0; spikes = 0;
        }
    }
}
