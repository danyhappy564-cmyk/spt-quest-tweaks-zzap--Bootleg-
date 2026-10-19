# spt-quest-tweaks-zzap--Bootleg- v4

**태그:** `v4` (master `e4c5efa`)

**원작자:** sgtlaggy — [sgtlaggy/spt-quest-tweaks](https://github.com/sgtlaggy/spt-quest-tweaks) (MIT)
**이전 릴리즈:** v3 (GitHub 릴리즈 `v3`, 그 뒤 커밋 3개) → **이번: v4** (버그 수정 — 서버 4.11.1 / F12 플러그인 1.6.1)

**<변경점>**

**1. QuestTracker 모드 화면에서 `[퀘스트 완화됨]` 표시가 화면을 덮을 만큼 크게 나오던 문제 수정**
- DrakiaXYZ의 QuestTracker를 같이 쓰면, 레이드 중 오른쪽 퀘스트 패널에 빨간 `[퀘스트 완화됨: …]` 글씨가 한 글자씩 세로로 쌓일 만큼 거대하게 나왔습니다.
- 원인: 완화 표시에는 "목표 글자 대비 90% 크기"라는 꾸밈 표시가 붙어 있습니다. 게임 기본 퀘스트 화면은 이걸 제대로 읽지만, QuestTracker는 옛날 방식 글자 상자를 써서 같은 표시를 "90픽셀"로 읽었습니다.
- 수정: 그런 옛날 방식 글자 상자에 완화 표시가 들어갈 때만 크기를 그 상자의 실제 글자 크기 기준으로 바꿔 넣습니다(예: 글자 크기 14 → 표시 13). 그 상자가 지원하지 않는 가운데/오른쪽 정렬 표시는 빼고, 꾸밈 글자를 아예 지원하지 않는 상자면 색·크기 표시 없이 글자만 남깁니다.
- 게임 기본 퀘스트 화면(작업 목록, 레이드 중 퀘스트 목표)은 바뀐 것이 없습니다.
- 확인 상태: 빌드만 확인, 게임 미검증 (QuestTracker 화면 확인 대기).

**2. 기타**
- 서버 모드 버전 4.11.0 → 4.11.1 (서버 코드 변경 없음, 이번 릴리즈 zip 구분용). F12 플러그인 1.6.0 → 1.6.1.
- README 맨 위 원작자 표기를 한 줄씩 나눠 정리, 변경 이력이 11개가 되어 `changelog/` 폴더로 분리.

**알려진 점**
- QuestTracker 패널에서는 F12 `완화 표시 위치`를 가운데/오른쪽으로 해도 항상 왼쪽에 나옵니다(QuestTracker 글자 상자가 정렬 표시를 지원하지 않음). 게임 기본 화면에서는 설정대로 나옵니다.
- QuestTracker에서 표시가 여전히 이상하면 F12 `완화 표시 붙이기`를 끄면 표시 자체가 사라집니다(완화 기능은 그대로).

**설치 / 업데이트**
- `sgtlaggyQuestTweaks-4.11.1.zip` 압축을 풀어 SPT 폴더에 덮어쓰기.
- zip을 덮어쓰면 `SPT_Runtime\user\mods\sgtlaggyQuestTweaks\config.json`이 기본값으로 바뀝니다. 쓰던 설정을 유지하려면 덮어쓰기 전에 백업했다가 다시 넣어 주세요.
- 이번에 실제로 바뀐 파일은 `BepInEx\plugins\QuestTweaksLive.dll`(F12 플러그인)입니다.

------------------------------------------------------------------------------------------------------------------------------------------------------

**<Changes (English)>**

**1. Fixed: the `[퀘스트 완화됨]` (relaxed) tag showing huge in the QuestTracker panel**
- With DrakiaXYZ's QuestTracker, the red relaxed tag in the in-raid quest panel was drawn so large it covered the screen.
- Cause: the tag uses a TextMeshPro "90% size" rich-text tag. The game's own quest UI reads it correctly, but QuestTracker uses legacy uGUI Text, which reads `<size=90%>` as 90 pixels and has no `<align>`.
- Fix: only when the tag is set on a legacy uGUI Text, the percent size is converted to pixels of that text's font size and align tags are dropped (all tags if rich text is off).
- The game's own quest screens are unchanged.
- Status: build verified, not yet tested in game.

**2. Other**
- Server mod 4.11.0 -> 4.11.1 (no server code change, release identification). F12 plugin 1.6.0 -> 1.6.1.
- README credits split into separate lines; changelog moved into `changelog/`.

**Known issues**
- In the QuestTracker panel the tag is always left-aligned, regardless of the F12 tag position setting.
- If it still looks wrong there, turn off the F12 "show relaxed tag" option (relaxations keep working).

**Install / update**
- Extract `sgtlaggyQuestTweaks-4.11.1.zip` into your SPT folder and overwrite.
- Overwriting resets `SPT_Runtime\user\mods\sgtlaggyQuestTweaks\config.json` to defaults. Back it up first if you want to keep your settings.

------------------------------------------------------------------------------------------------------------------------------------------------------

**!!!!!!!!!!!PLEASE READ THIS!!!!!!!!!!!**

Hi everyone,

I'd like to share a few thoughts and important warnings regarding the process of porting mods from version 4.0 to 4.1.

Following the recent "ECOT" mod incident, I've had a lot of time to reflect on my actions.
I’m not here to lecture anyone—I’m writing this simply in the hope that you’ll keep these points in mind.


**1. I am not a professional programmer; I am mostly a "vibe coder" who relies heavily on AI.**

By that, I mean I’m not someone who spends days designing and painstakingly crafting mods by hand from scratch.
At the same time, having tinkered with simple mod edits back in the TS/JS (SPT 2.3.1) days, I know firsthand how much time, effort, and care goes into this process.
Therefore, even if a mod is covered under an MIT License, if the original author requests that I delete the source code and stop distribution, I will willingly comply.


**2. Please DO NOT re-distribute or re-upload these modified mods to 3rd/4th party places.**

Even if my ported version has some fixes or improvements, please do not treat it as a long-term solution. Unlike official releases on "THE FORGE," I do not perform thorough debugging or full security scans.
Furthermore, imagine how disruptive it would be if someone mistook my ported build for an "official release" and pestered the original author about bugs in my version. It would be terrible.
Moving forward, I intend to approach any porting work with the utmost respect for original modders.
If I had spent days pouring my heart into making a mod, only to have someone take my code and modify it however they pleased, I wouldn't feel good about it either.
Therefore, when writing README.md files on GitHub, I will always credit the original creators, and if it's not a mod I built from scratch, I will fully respect the original modder's decisions and opinions.


**3. Please respect the original creators.**

If people ignore warning 2. and act as if my port is the "real deal," I would feel immense guilt.
Please do not do that. As the saying goes, "When in Rome, do as the Romans do"—and showing proper respect and courtesy is essential.
Instead, please visit the original creators' comment sections on The Forge to leave warm words of appreciation, encouragement, or even buy them a coffee/leave a tip if you can


**Thank you for reading this long post.**
**Stay safe and stay happy!**

**^^7**

------------------------------------------------------------------------------------------------------------------------------------------------------

**!!!!!!!!!!!꼭 읽어주세요!!!!!!!!!!**

안녕하세요 여러분

4.0 -> 4.1로 포팅하는 과정에 대해 드릴 말씀과 주의사항을 전달하고자 합니다.

이번 "ECOT" 모드 사건 이후로, 많은 반성의 계기를 가지게 되었습니다

뭔가, 설교를 드리는게 아니라 참고 해주셨으면 하는 마음에 글을 작성합니다.


**1. 저는 전문 프로그래머가 아니고, AI를 주로 이용하는 바이브코더입니다.**

해당말의 뜻은, 저는 매일 구상하고 힘들게 한땀한땀 손으로 모드를 만드는 사람이 아니고

또한, TS/JS (SPT 2.3.1) 시절에 간단하게 모드 수정을 거치며 이 과정이 얼마나 노력을 들이고, 시간이 필요한지 잘 알고 있습니다.

그렇기에, 해당 모드를 수정하면서 아무리 MIT 라이선스를 받았더라도 원 모드 제작자가 소스코드 삭제 및 배포를 중단해달라고 하면 중단할 의향이있습니다.


**2. 무단으로 수정한 모드를 "3차 4차 배포하지 마십쇼"**

제가 만든 버전이 개선점이 있어도, 오래 사용하지 마세요 저는 "FORGE" 에 올린 것 처럼 바이러스 검사나 디버깅을 완벽하게 수행하지 않습니다.

또한, 제가 포팅한 버전을 "진짜 릴리즈된 버전" 이라고 생각하고, 제 포팅 모드를 들고 원작자에게 가면 얼마나 민폐일까요? 끔찍합니다

저는 모더들을 최대한 존중하는 방향으로 포팅할 계획입니다.

아마, 제가 모드를 제작할 때 하루를 갈아넣어 만들었는데 누군가가 멋대로 코드를 뺏겨 지 멋대로 작성했다면 기분을 썩 좋지않을 것 같습니다.

고로 GITHUB에 README.MD 작성 시, 원작자 표기 및 제가 실제로 제작하지 않은 모드라면 최대한 해당 모드를 제작한 모더의 의견을 존중하는 방향으로 나아갈 것입니다.

**3. 원작자를 존중해주세요**

만일 2번 주의사항을 어겼을 시, 제가 포팅한 모드가 "진짜 모드다!" 이런 느낌이면 진짜 죄책감에 휩싸일 것 같습니다.

그런 짓은 하지말아주고, 로마에 왔으면 로마법을 지키듯이 한국에서는 예의를 갖추는 것이 미덕입니다.

해당 모드 제작자의 FORGE COMMENT 창에 들어가 따뜻한 위로와 감사하다는 격려 또는 그들에게 TIP을 건네주세요


**긴 글 읽어주셔서 감사합니다.** 

**행복하세요! ^^7**
