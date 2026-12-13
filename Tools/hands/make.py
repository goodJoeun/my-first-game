# 손을 처음부터 다시 만든다. 사진(handphoto.py)은 D:/sdgen/hand 에 있는 것을 그대로 쓴다 (윤곽이 크게 바뀌면 그것부터 다시).
import subprocess, sys
for s in ("handrig.py", "handskin.py", "handmix.py", "handexport.py"): print("==", s, flush=True); subprocess.run([sys.executable, s], check=True)
