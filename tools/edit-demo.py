# Builds game/builds/video/SkySquad-demo.mp4 from the clips and raw recordings (tools/record-clips.sh) and the
# voice-over takes in voiceovers/ (gitignored). Each voice line gets matching footage cut to its length, the game
# sound ducked under the voice. Run: python3 -I tools/edit-demo.py (needs ffmpeg). The URL card at the end is
# game/builds/video/edit/url.png, rendered by: swift tools/edit-demo-url.swift game/assets/fonts/PixelifySans.ttf <out.png>
import subprocess, os, json
ROOT="/Users/chang/RiderProjects/Sky Squad"
V=f"{ROOT}/game/builds/video"; RAW=f"{V}/raw"; CL=f"{V}/clips"; VO=f"{ROOT}/voiceovers"
OUT=f"{V}/edit"; os.makedirs(OUT, exist_ok=True)
FONT=f"{ROOT}/game/assets/fonts/PixelifySans.ttf"
LEAD, TAIL = 0.15, 0.30

def dur(p): return float(subprocess.check_output(["ffprobe","-v","error","-show_entries","format=duration","-of","csv=p=0",p]).decode())

# (name, voice file, [ (source, start, end) ... ], options)
T=f"{RAW}/title.avi"; O=f"{RAW}/opening.avi"; S=f"{RAW}/showcase.avi"; C=f"{RAW}/comeback.avi"; H=f"{RAW}/heartbreak.avi"; A=f"{CL}/10-attract.mp4"
# (name, voice take, [(source, start, end, speed) ...], options). Every part starts on the moment the line is about;
# a too-short moment is slowed slightly or a laning stretch repeats, instead of pulling in the scene before or after.
segs = [
 ("01-intro",     "20261220 173822", [(T, 0.0, 10.97, 1)], {}),
 ("02-memes",     "20261220 174014", [(T, 10.97, 22.81, 1)], {}),
 ("03-title",     "20261220 174057", [(T, 22.81, 33.27, 1)], {"extra":1.5}),
 ("04-setup",     "20261220 174222", [(O, 2.35, 3.05, 1), (O, 3.05, 6.42, 1.087), (O, 6.42, 11.53, 0.853), (O, 11.53, 16.10, 0.75)], {}),
 ("05-match",     "20261220 174326", [(S, 151.12, 156.90, 0.75), (S, 155.30, 156.90, 0.41, "gold"), (S, 156.93, 160.45, 0.5), (S, 160.45, 162.99, 1)], {}),
 ("06-victory",   "20261220 174355", [(S, 171.42, 173.86, 0.553)], {"extra":1.5}),
 ("07-cards",     "20261220 174445", [(S, 173.88, 180.20, 0.63), (S, 180.20, 181.75, 1)], {}),
 ("08-smite",     "20261220 174541", [(S, 203.85, 213.75, 1)], {}),
 ("09-outplay",   "20261220 174614", [(S, 89.25, 93.95, 0.637)], {}),
 ("10-skillshot", "20261220 174634", [(S, 184.75, 193.15, 0.93)], {}),
 ("11-loss",      "20261220 174704", [(C, 148.35, 150.07, 1), (C, 150.07, 154.00, 0.62), (C, 154.00, 156.85, 1)], {"extra":2.0}),
 ("12-final",     "20261220 174743", [(S, 222.98, 226.60, 1), (S, 236.75, 248.15, 1)], {"extra":4.0}),
 ("13-trashtalk", "20261220 174818", [(f"{CL}/13-trashtalk.mp4", 0.35, 4.85, 1), (H, 217.30, 222.23, 1)], {}),
 ("14-champions", "20261220 174839", [(S, 262.50, 270.81, 1)], {"extra":3.0}),
 ("15-outro",     "20261220 174909", [(A, 0.0, 8.21, 1)], {"url":True, "extra":2.0}),
]
VF="scale=1920:1080,fps=60,format=yuv420p"
plan=[]
for name, vo, parts, opt in segs:
    vopath=f"{VO}/{vo}.m4a"; D=round(dur(vopath)+LEAD+TAIL+opt.get("extra",0),3)
    plan.append((name,vopath,D,parts,opt))
for name,vopath,D,tmp,opt in plan:
    out=f"{OUT}/{name}.mp4"
    inputs=[]; fc=[]; vlabels=[]; alabels=[]
    for i,part in enumerate(tmp):
        src,st,en,sp = part[:4]
        zoom = ",crop=512:288:704:700,scale=1920:1080:flags=neighbor" if len(part) > 4 and part[4]=="gold" else ""
        inputs+=["-ss",f"{st:.3f}","-t",f"{en-st:.3f}","-i",src]
        fc.append(f"[{i}:v]{VF}{zoom},setpts=(PTS-STARTPTS)/{sp}[v{i}]")
        at = "" if sp==1 else (f",atempo={sp}" if sp>=0.5 else f",atempo={sp**0.5:.5f},atempo={sp**0.5:.5f}")
        fc.append(f"[{i}:a]aresample=48000,aformat=channel_layouts=stereo,asetpts=PTS-STARTPTS{at}[a{i}]")
        vlabels.append(f"[v{i}]"); alabels.append(f"[a{i}]")
    n=len(tmp)
    fc.append("".join(v+a for v,a in zip(vlabels,alabels))+f"concat=n={n}:v=1:a=1[vc][ac]")
    # hold the last frame if the footage is shorter than the voice
    vchain=f"[vc]tpad=stop_mode=clone:stop_duration={D}"
    vo_i=n
    inputs+=["-i",vopath]
    if opt.get("url"):
        inputs+=["-loop","1","-i",f"{V}/edit/url.png"]
        fc.append(vchain+f",trim=duration={D}[vt]")
        fc.append(f"[{n+1}:v]format=rgba,fade=t=in:st=0.6:d=0.4:alpha=1[u]")
        fc.append(f"[vt][u]overlay=0:H-190:shortest=1,trim=duration={D}[vout]")
    else:
        fc.append(vchain+f",trim=duration={D}[vout]")
    # Game sound: clearly audible in the gaps (about -15 dB), ducked under the voice by a sidechain compressor.
    fc.append(f"[ac]apad,atrim=duration={D},volume=0.18,afade=t=in:d=0.08,afade=t=out:st={D-0.08}:d=0.08[game]")
    fc.append(f"[{vo_i}:a]aresample=48000,aformat=channel_layouts=stereo,loudnorm=I=-16:TP=-1.5:LRA=11,adelay={int(LEAD*1000)}|{int(LEAD*1000)},apad,atrim=duration={D},asplit=2[voice][key]")
    fc.append("[game][key]sidechaincompress=threshold=0.015:ratio=8:attack=25:release=400:makeup=1[ducked]")
    fc.append("[ducked][voice]amix=inputs=2:duration=first:normalize=0[aout]")
    cmd=["ffmpeg","-v","error","-y",*inputs,"-filter_complex",";".join(fc),"-map","[vout]","-map","[aout]",
         "-c:v","libx264","-preset","medium","-crf","18","-r","60","-c:a","aac","-b:a","192k","-ar","48000","-t",f"{D}",out]
    subprocess.run(cmd,check=True)
    foot=sum((p[2]-p[1])/p[3] for p in tmp)
    print(f"{name:14s} voice+pad={D:6.2f} footage={foot:6.2f} hold={max(0,D-foot):5.2f} actual={dur(out):6.2f}")

with open(f"{OUT}/list.txt","w") as f:
    for name,*_ in plan: f.write(f"file '{OUT}/{name}.mp4'\n")
final=f"{V}/SkySquad-demo.mp4"
subprocess.run(["ffmpeg","-v","error","-y","-f","concat","-safe","0","-i",f"{OUT}/list.txt",
  "-vf","fade=t=in:d=0.4","-af","afade=t=in:d=0.3",
  "-c:v","libx264","-preset","medium","-crf","18","-c:a","aac","-b:a","192k",final],check=True)
print("FINAL", final, round(dur(final),2))
