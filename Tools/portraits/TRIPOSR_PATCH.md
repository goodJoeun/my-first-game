# TripoSR 고친 곳 (D:\sdgen\TripoSR, github.com/VAST-AI-Research/TripoSR)

가중치는 huggingface.co/stabilityai/TripoSR 의 `config.yaml`, `model.ckpt` 를 `D:\sdgen\TripoSR-weights` 에 받았다.
환경 변수: `HF_HOME=D:\sdgen\hf` (facebook/dino-vitb16 config), `U2NET_HOME=D:\sdgen\u2net` (rembg 배경 제거 모델).

1. `tsr/models/isosurface.py` — torchmcubes(컴파일 필요) 대신 PyMCubes. **정점 축을 뒤집어야 한다**: 원본 코드는 torchmcubes 가 (z, y, x) 순서로 준다고 보고 다시 뒤집는데 PyMCubes 는 입력 축 순서로 준다.
   뒤집지 않으면 메시가 돌아가 나오고 **색을 엉뚱한 자리에서 읽는다** (처음에 이 실수로 옆·뒤 색이 탁했다).

```python
import mcubes

def marching_cubes(level, iso):
    v, f = mcubes.marching_cubes(level.detach().cpu().float().numpy(), iso)
    return torch.from_numpy(v[:, ::-1].astype(np.float32)), torch.from_numpy(f.astype(np.int64))
```

2. `tsr/system.py` `from_pretrained` — transformers 5 는 ViT 층 이름이 다르다. `model.load_state_dict(ckpt)` 앞에서 이름을 바꾼다:
   `image_tokenizer.model.encoder.layer.N.attention.attention.query` → `image_tokenizer.model.layers.N.attention.q_proj`
   (key → k_proj, value → v_proj, attention.output.dense → attention.o_proj, intermediate.dense → mlp.fc1, output.dense → mlp.fc2, 나머지는 encoder.layer.N → layers.N).

좌표: TripoSR 메시는 카메라 쪽이 +x, 입력 사진 오른쪽이 +y, 위가 +z, 카메라 거리 1.9, 사진 중심 = 입력 중심.
