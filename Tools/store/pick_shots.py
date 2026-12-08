# 상점 스크린샷 고르기 (PLAN_RELEASE 5단계, 12-09).
# 봇이 찍은 원본(기본 D:/sdgen/shots, 저장소 밖)에서 골라 1920x1080 으로 줄여
# Docs/store/screenshots/ko/, Docs/store/screenshots/en/ 에 둔다.
# 쓰는 법: python Tools/store/pick_shots.py [shots 폴더]
# 원본 찍는 명령은 Docs/store/STORE_PAGE.md '다시 만들기'.
import glob
import os
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Docs", "store", "screenshots")
W, H = 1920, 1080

# (파일 이름, 한국어 원본, 영어 원본). 둘이 같으면 글·단추 없는 화면(-botclean)이라 두 언어에 같이 쓴다.
# 원본 이름의 * 는 앞 번호(봇이 찍은 차례)라 다시 찍어도 맞는다.
# 비 오는 매장 바깥(계획의 후보)은 게임에 비 날씨가 없어 '유리의 손가락 글씨'로 바꿨다.
SHOTS = [
    # 그림자 없는 손님 (1일차 05:10, 관찰 칸에 '비가 오지 않는데 접힌 우산'), 계산대 화면 그대로
    ("01_shadowless", "st_tour/*_D1_D1_06_shadow.jpg", "st_d1_en/*_D1_D1_06_shadow.jpg"),
    # 길 건너에서 본 매장, 불이 꺼졌다 돌아오자 유리 안에 선 검은 사람 (캡슐 그림과 같은 순간, out_store_dark)
    ("02_someone_inside", "st_fear4k/*_fear_store_someone_1_clean.jpg", "st_fear4k/*_fear_store_someone_1_clean.jpg"),
    # 수칙 노트 4일차 (규칙 쪽)
    ("03_rulebook", "st_ui_ko/*_ui_notes_d4.jpg", "st_ui_en/*_ui_notes_d4.jpg"),
    # 워크인 잡무 뒤 매장 유리를 덮은 내 얼굴 실종 전단, 바닥의 발자국
    ("04_my_face_posters", "st_walkin/*_D6_posters_mid_clean.jpg", "st44_walkin_en/*_D6_posters_mid_clean.jpg"),
    # 바깥 골목, 횡단보도를 건너 달려온 사람
    ("05_runner", "st_fear4k/*_fear_runner_lunge_clean.jpg", "st_fear4k/*_fear_runner_lunge_clean.jpg"),
    # 신분증 확인 (손님 얼굴과 신분증 사진)
    ("06_id_check", "st_ui_ko/*_ui_idcard.jpg", "st_ui_en/*_ui_idcard.jpg"),
    # 7일차 매장 순찰, 진열대 앞에 선 검은 사람 (글 없는 화면. 영어 투어는 다른 시드라 7일차에 이것이 없었다)
    ("07_patrol_stalker", "st_tour/*_D7_notice_stalker_clean.jpg", "st_tour/*_D7_notice_stalker_clean.jpg"),
    # 김 서린 유리의 손가락 글씨 ('왜 나갔어 / 들어와')
    ("08_glass_writing", "st44_glass_ko/*_D4_out_glass_writing_L2_close_clean.jpg", "st44_glass_en/*_D4_out_glass_writing_L2_close_clean.jpg"),
    # 길 건너편에서 이어지다 끊긴 맨발 자국
    ("09_footprints", "st_tour/*_D6_notice_out_road_footprints_clean.jpg", "st_tour/*_D6_notice_out_road_footprints_clean.jpg"),
    # 아침 정산 영수증
    ("10_settlement", "st_ui_ko/*_ui_settlement.jpg", "st_ui_en/*_ui_settlement.jpg"),
]


def fit(im):
    if im.size[0] < W or im.size[1] < H:
        raise SystemExit("too small: %s" % (im.size,))
    if abs(im.size[0] * H - im.size[1] * W) > im.size[1]:
        raise SystemExit("not 16:9: %s" % (im.size,))
    return im.convert("RGB").resize((W, H), Image.LANCZOS) if im.size != (W, H) else im.convert("RGB")


def main():
    shots = sys.argv[1] if len(sys.argv) > 1 else "D:/sdgen/shots"
    for lang in ("ko", "en"):
        os.makedirs(os.path.join(OUT, lang), exist_ok=True)
    for name, ko, en in SHOTS:
        for lang, src in (("ko", ko), ("en", en)):
            found = sorted(glob.glob(os.path.join(shots, src)))
            if len(found) != 1:
                raise SystemExit("%s: %d files for %s" % (name, len(found), src))
            src = os.path.relpath(found[0], shots).replace("\\", "/")
            im = fit(Image.open(found[0]))
            dst = os.path.join(OUT, lang, name + ".jpg")
            im.save(dst, quality=92, subsampling=0, optimize=True)
            print(lang, name, "<-", src)


if __name__ == "__main__":
    main()
