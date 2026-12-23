"""
Membuat file suara Pak Arif dari daftar kalimat yang ditulis menu Unity
"NetBuilder > Tulis Daftar Ucapan Pak Arif".

Suara: Microsoft Edge neural TTS (id-ID-ArdiNeural), lewat paket Python edge-tts (perlu internet).
    pip install edge-tts
    python Tools/buat_suara_pak_arif.py            # hanya kalimat yang belum punya suara
    python Tools/buat_suara_pak_arif.py --ulang    # buat ulang semuanya (misalnya setelah ganti gaya suara)

File lama yang kalimatnya sudah tidak dipakai ikut dihapus.
"""
import asyncio
import re
import sys
from pathlib import Path

import edge_tts

VOICE = "en-US-AndrewMultilingualNeural"  # suara percakapan multibahasa: lebih berekspresi daripada id-ID-ArdiNeural
RATE = "+0%"
PITCH = "+0Hz"
VOLUME = "+50%"  # lebih keras dari musik latar

# Singkatan dieja cara Indonesia; tanpa ini "Lab ANBK" terbaca "laba-nbk".
EJAAN = {
    "ANBK": "a-en-be-ka",
    "TKJ": "te-ka-je",
    "IP": "ai-pi",
    "PC": "pi-si",
    "SSID": "es-es-ai-di",
}


SATUAN = ["nol", "satu", "dua", "tiga", "empat", "lima", "enam", "tujuh", "delapan", "sembilan",
          "sepuluh", "sebelas"]


def terbilang(n: int) -> str:
    """Angka 0–999 dalam kata bahasa Indonesia. Suara multibahasa membaca angka dalam bahasa Inggris ("seven")."""
    if n < 12:
        return SATUAN[n]
    if n < 20:
        return SATUAN[n - 10] + " belas"
    if n < 100:
        return SATUAN[n // 10] + " puluh" + ("" if n % 10 == 0 else " " + SATUAN[n % 10])
    ratus = "seratus" if n // 100 == 1 else SATUAN[n // 100] + " ratus"
    return ratus + ("" if n % 100 == 0 else " " + terbilang(n % 100))


def ucapan(text: str) -> str:
    """Teks yang dibacakan (bukan yang tampil): singkatan dieja, kata HURUF BESAR dibaca sebagai kata biasa, angka jadi kata."""
    def kata(m: re.Match) -> str:
        w = m.group(0)
        if w in EJAAN:
            return EJAAN[w]
        return w.capitalize() if len(w) > 1 else w  # "LAB KOMPUTER LAMA" -> "Lab Komputer Lama"
    text = re.sub(r"\b[A-Z]{2,}\b", kata, text)
    # Alamat IP: "192.168.30.0/24" -> "... titik ... garis miring dua puluh empat".
    text = re.sub(r"(?<=\d)\.(?=\d)", " titik ", text).replace("/", " garis miring ")
    return re.sub(r"\d+", lambda m: terbilang(int(m.group(0))), text)


assert terbilang(7) == "tujuh" and terbilang(11) == "sebelas" and terbilang(24) == "dua puluh empat"
assert terbilang(192) == "seratus sembilan puluh dua" and terbilang(168) == "seratus enam puluh delapan"
assert ucapan("Lab ANBK 7 dari 8") == "Lab a-en-be-ka tujuh dari delapan"
assert ucapan("192.168.30.0/24") == "seratus sembilan puluh dua titik seratus enam puluh delapan titik tiga puluh titik nol garis miring dua puluh empat"

project = Path(__file__).resolve().parent.parent
listing = project / "Assets/_NetBuilder/Audio/daftar_ucapan_pak_arif.txt"
out_dir = project / "Assets/_NetBuilder/Resources/Suara Pak Arif"


async def main(redo: bool) -> None:
    if not listing.exists():
        sys.exit(f"Daftar belum ada: {listing}\nJalankan dulu menu Unity NetBuilder > Tulis Daftar Ucapan Pak Arif.")
    lines = [l.split("\t", 1) for l in listing.read_text(encoding="utf-8").splitlines() if "\t" in l]
    out_dir.mkdir(parents=True, exist_ok=True)

    wanted = {key for key, _ in lines}
    for old in out_dir.glob("*.mp3"):
        if old.stem not in wanted:
            old.unlink()
            Path(str(old) + ".meta").unlink(missing_ok=True)
            print(f"hapus  {old.name}")

    made = 0
    for key, text in lines:
        target = out_dir / f"{key}.mp3"
        if target.exists() and not redo:
            continue
        for attempt in range(4):  # layanan kadang memutus koneksi; coba lagi sebentar kemudian
            try:
                await edge_tts.Communicate(ucapan(text), VOICE, rate=RATE, volume=VOLUME, pitch=PITCH).save(str(target))
                break
            except edge_tts.exceptions.EdgeTTSException as e:
                if attempt == 3:
                    raise
                print(f"ulang  {target.name}: {e.__class__.__name__}")
                await asyncio.sleep(5 * (attempt + 1))
        made += 1
        print(f"buat   {target.name}  {text[:60]}")
    print(f"Selesai: {made} file baru, {len(lines)} kalimat total. Kembali ke Unity agar file diimpor.")


if __name__ == "__main__":
    asyncio.run(main("--ulang" in sys.argv))
