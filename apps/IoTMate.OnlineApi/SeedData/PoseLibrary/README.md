# IoTMate 自有姿势参考图

这四张 PNG 于 2026-10-29 为 IoTMate 姿势库独立绘制，使用二维坐标、几何线条和灰色人偶表达动作；未复制或描摹 AI Pose Gallery / POSE-DB-01 的图片。

| 文件 | 视角与动作 |
| --- | --- |
| standing.png | 正面全身，一手叉腰、一臂侧伸 |
| seated.png | 正面全身，坐在方凳上、双手放膝上 |
| side.png | 左向侧面全身，迈步与摆臂 |
| raised.png | 正面全身，一臂过头、一臂水平 |

图片均为 1024×1536。中文动作描述和稳定标识由 `Services/PoseLibrary.cs` 定义。预览和上游模型输入均使用同一张 PNG，随 API 构建及发布复制到运行目录。

首轮真实生图对照、来源说明和哈希回执见仓库文档 `docs/iotmate-pose-library-validation-2026-10-29.md`。图片只提供动作与机位参考，不保证关节位置、人物身份或商品细节严格一致。
