<div dir="rtl" align="right">

# التحقق

[English](../verification.md) | **العربية**

تسجّل هذه الصفحة ما شُغّل، وعلى أي جهاز، وما عاد. والأرقام أدناه من جلسة واحدة
في 2 ديسمبر 2026.

البيئة:

```text
Linux 7.3.6-zen1-1-zen x86_64
Arch Linux
.NET SDK 10.0.114
```

يشغّل سير عمل CI أوامر الاختبار والحزم نفسها على Ubuntu 24.04 مع SDK الإصدار
`10.0.x`.

## البناء

```sh
dotnet restore tests/Vestige.Tests/Vestige.Tests.csproj --locked-mode
dotnet build src/Vestige/Vestige.csproj --no-restore -c Release --nologo
```

```text
  Vestige -> /home/sifr/Workspaces/sifr/repos/Vestige/src/Vestige/bin/Release/net10.0/vestige.dll

Build succeeded.
    0 Warning(s)
    0 Error(s)

Time Elapsed 00:00:03.74
```

يعامل البناء التحذيرات كأخطاء عبر `Directory.Build.props`، فصفر تحذيرات مفروض
لا عارض.

## الاختبارات

```sh
dotnet test tests/Vestige.Tests/Vestige.Tests.csproj --no-restore --nologo
```

```text
  Vestige -> /home/sifr/Workspaces/sifr/repos/Vestige/src/Vestige/bin/Debug/net10.0/vestige.dll
  Vestige.Tests -> /home/sifr/Workspaces/sifr/repos/Vestige/tests/Vestige.Tests/bin/Debug/net10.0/Vestige.Tests.dll
Test run for /home/sifr/Workspaces/sifr/repos/Vestige/tests/Vestige.Tests/bin/Debug/net10.0/Vestige.Tests.dll (.NETCoreApp,Version=v10.0)
A total of 1 test files matched the specified pattern.

Passed!  - Failed:     0, Passed:    47, Skipped:     0, Total:    47, Duration: 11 s - Vestige.Tests.dll (net10.0)
```

تأتي الحالات الـ47 من خمس مجموعات:

- `CaptureIntegrationTests` يشغّل ثلاثة التقاطات EventPipe حية لـ
  `samples/AllocationWorkload`: التقاط إصدار 1، والتقاط إصدار 2 مع تحليل
  الجذور، والتقاط إصدار 3 مع مسارات الملكية. ويتحقق من JSON المكتوب، وبيانات
  الأنواع والجذور المجمّعة، والفرق. وتعود هذه الاختبارات مبكرًا على مضيف غير
  يونكسي أو عندما يتعذّر بناء العينة، فينجح تشغيل وحدات دون اتصال دون ممارسة
  مسار الالتقاط.
- `DiffReportTests` يغطي فروق الأنواع الموجبة فقط، والترتيب المستقر، وحد
  الميزانية الصارم، وقائمة السماح، ودورات الإصدارات 1/2/3، وبوابات الإصدارات
  غير المتوافقة، ورفض المستندات المشوهة أو المتناقضة.
- `HeapGraphBuilderTests` يغطي ربط الحواف، وفشل الحافة المقتطعة، وتجميع
  البايتات السطحية حسب اسم النوع.
- `OwnershipRetentionTests` يغطي جمع المجموعات أمام إجماليات نوع الجذر، وتقسيم
  النوع، وبناء الدليل واقتطاعه، والحتمية، واستبعاد الكائنات المشتركة، ودليل
  المرشح وحده عند النمو، وعدّادات المجموعات المستحيلة.
- `RetentionGraphTests` يغطي قابلية الوصول عبر المراجع المشتركة، والاحتفاظ
  الحصري بالمهيمنات، والكائنات غير الجذرية، وتقسيم نوع الجذر، والحتمية.

## الحزمة

```sh
dotnet pack src/Vestige/Vestige.csproj --no-restore -c Release -o artifacts --nologo
```

```text
  Vestige -> /home/sifr/Workspaces/sifr/repos/Vestige/src/Vestige/bin/Release/net10.0/vestige.dll
  Vestige -> /home/sifr/Workspaces/sifr/repos/Vestige/src/Vestige/bin/Release/net10.0/publish/
  Successfully created package '/home/sifr/.cache/vestige-tmp/artifacts/vestige-cli.0.2.0.nupkg'.
```

الحزمة بحجم 5,571,016 بايت وتحتوي إعدادات الأداة والتجميعة وREADME والترخيص:

```text
vestige-cli.nuspec
tools/net10.0/any/DotnetToolSettings.xml
tools/net10.0/any/vestige.dll
README.md
LICENSE
```

يعلن nuspec أن `<license type="expression">MIT</license>` و
`Copyright (c) 2026 Mohamed Salahy`، فبيانات تعريف الحزمة تطابق ترخيص
المستودع.

وتُثبَّت من مصدر محلي في بيان أدوات جديد:

```sh
cd /home/sifr/.cache/vestige-tmp/tool-final-1836410
dotnet new tool-manifest --force
dotnet tool install vestige-cli --version 0.2.0 --add-source /home/sifr/Workspaces/sifr/repos/Vestige/artifacts --ignore-failed-sources
dotnet vestige --help
```

```text
You can invoke the tool from this directory using the following commands: 'dotnet tool run vestige' or 'dotnet vestige'.
Tool 'vestige-cli' (version '0.2.0') was successfully installed. Entry is added to the manifest file /home/sifr/.cache/vestige-tmp/tool-final-1836410/dotnet-tools.json.
Usage: vestige diff <baseline.json> <candidate.json> [--fail-over <bytes>] [--allow <type>] [--by-root-kind [--fail-over-root-kind <bytes>]] [--by-ownership [--fail-over-ownership <bytes>]]
       vestige capture --pid <process-id> --output <snapshot.json> [--duration <milliseconds>] [--root-analysis] [--ownership-paths]
Compare retained bytes and object counts by type. Exit 1 when the budget is exceeded.
--by-ownership also reports which retained type grew under which root kind, with an observed ownership path.
```

## الالتقاط والفرق من طرف إلى طرف

العينة التجريبية هي `samples/RetentionLeak`. تخصص مصفوفة واحدة من
`RetentionLeak.RetainedRecord` وتخزّنها في حقل ساكن، فيصير المصفوفة جذر GC
عاديًا. كل سجل 64 بايت، فـ 65,536 سجلًا تساوي 4,194,304 بايت من الحمولة.

عملية خط الأساس لا تحتفظ بأي سجل. وعملية المرشح تحتفظ بـ 65,536. وهما تشغيلان
منفصلان، كما ينبغي لبوابة تراجعات.

```sh
V=/home/sifr/Workspaces/sifr/repos/Vestige
D=/home/sifr/.cache/vestige-tmp/demo
mkdir -p "$D"
cd "$D"

"$V/samples/RetentionLeak/bin/Release/net10.0/RetentionLeak" --records 0 --hold 120 &
baseline=$!
sleep 1
"$V/src/Vestige/bin/Release/net10.0/vestige" capture \
  --pid "$baseline" --output baseline.json --duration 2000 --ownership-paths
kill "$baseline"

"$V/samples/RetentionLeak/bin/Release/net10.0/RetentionLeak" --records 65536 --hold 120 &
candidate=$!
sleep 1
"$V/src/Vestige/bin/Release/net10.0/vestige" capture \
  --pid "$candidate" --output candidate.json --duration 2000 --ownership-paths
kill "$candidate"
```

```text
baseline workload: RetentionLeak PID 1806639, records 0
Wrote heap snapshot to baseline.json
baseline capture exit=0
candidate workload: RetentionLeak PID 1806713, records 65536
Wrote heap snapshot to candidate.json
candidate capture exit=0
```

كلتا اللقطتين إصدار 3. خط الأساس فيه 109 أنواع و3 أنواع جذور و90 مجموعة ملكية.
والمرشح فيه 111 نوعًا و3 أنواع جذور و92 مجموعة ملكية. ويحتوي المرشح هذا النوع
وهذه المجموعة:

```json
{ "name": "RetentionLeak.RetainedRecord[]", "retainedBytes": 4194328, "objectCount": 1 }
```

```json
{
  "kind": 0,
  "type": "RetentionLeak.RetainedRecord[]",
  "retainedBytes": 4194328,
  "objectCount": 1,
  "rootCount": 1,
  "evidence": {
    "path": ["Stack", "System.Object[]", "RetentionLeak.RetainedRecord[]"],
    "depth": 1,
    "truncated": false
  }
}
```

إجمالي البايتات هو 65,536 ضرب 64 زائد 24 بايتًا لترويسة المصفوفة. ولقطة خط
الأساس لا تحتوي نوع `RetentionLeak.RetainedRecord[]` إطلاقًا، فيستطيع الفرق
نسبة المصفوفة كلها إلى كائن جديد قابل للوصول من جذر.

البوابة الفاشلة:

```sh
"$V/src/Vestige/bin/Release/net10.0/vestige" diff baseline.json candidate.json --by-ownership --fail-over 4194304
```

```text
Type | Before bytes | After bytes | Delta bytes | Delta objects
RetentionLeak.RetainedRecord[] | 0 | 4194328 | +4194328 | +1
System.TimeSpan | 0 | 72 | +72 | +3
Retained-byte increase: 4194400; object-count increase: 4
Ownership | Root kind | Type | Before bytes | After bytes | Delta bytes | Delta objects | Delta roots | Evidence path
Ownership | Stack | RetentionLeak.RetainedRecord[] | 0 | 4194328 | +4194328 | +1 | +1 | depth 1 | Stack -> System.Object[] -> RetentionLeak.RetainedRecord[]
Ownership | Stack | System.TimeSpan | 0 | 72 | +72 | +3 | +1 | depth 1 | Stack -> System.Object[] -> System.TimeSpan
Exclusive ownership retention increase: 4194400; object-count increase: 4
Retention budget exceeded: 4194400 > 4194304 bytes.
exit=1
```

البوابة الناجحة، بميزانية فوق الإجمالي المقاس:

```sh
"$V/src/Vestige/bin/Release/net10.0/vestige" diff baseline.json candidate.json --by-ownership --fail-over 8388608
```

```text
Type | Before bytes | After bytes | Delta bytes | Delta objects
RetentionLeak.RetainedRecord[] | 0 | 4194328 | +4194328 | +1
System.TimeSpan | 0 | 72 | +72 | +3
Retained-byte increase: 4194400; object-count increase: 4
Ownership | Root kind | Type | Before bytes | After bytes | Delta bytes | Delta objects | Delta roots | Evidence path
Ownership | Stack | RetentionLeak.RetainedRecord[] | 0 | 4194328 | +4194328 | +1 | +1 | depth 1 | Stack -> System.Object[] -> RetentionLeak.RetainedRecord[]
Ownership | Stack | System.TimeSpan | 0 | 72 | +72 | +3 | +1 | depth 1 | Stack -> System.Object[] -> System.TimeSpan
Exclusive ownership retention increase: 4194400; object-count increase: 4
exit=0
```

وبوابة نوع الجذر ترى النمو نفسه:

```sh
"$V/src/Vestige/bin/Release/net10.0/vestige" diff baseline.json candidate.json --by-root-kind --fail-over-root-kind 4194304
```

```text
Type | Before bytes | After bytes | Delta bytes | Delta objects
RetentionLeak.RetainedRecord[] | 0 | 4194328 | +4194328 | +1
System.TimeSpan | 0 | 72 | +72 | +3
Retained-byte increase: 4194400; object-count increase: 4
Root kind | Before bytes | After bytes | Delta bytes | Delta objects
Stack | 53346 | 4247746 | +4194400 | +4
Exclusive root-kind retention increase: 4194400; object-count increase: 4
Root-kind retention budget exceeded: 4194400 > 4194304 bytes.
exit=1
```

صف `System.TimeSpan` وخط أساس نوع الجذر Stack البالغ 53,346 بايت حالة بيئة
تشغيل تختلف قليلًا بين عمليتين. وهي قياسات حقيقية لا قيم محقونة. وفرق المصفوفة
البالغ 4,194,328 بايت هو التسريب المعروف، وهو الصف الأول في كل تقرير.

قد تتغير الإجماليات ببضع مئات من البايتات بين التشغيلات لأن بيئة التشغيل تخصص
كائنات داخلية مختلفة في تشغيلات مختلفة. والنوع المسرّب لا يتغير. وعلى البوابة أن
تضبط ميزانيتها واضعة هذا الضجيج في الحساب، أو تصفي أنواع بيئة التشغيل المعروفة
بـ `--allow`.

## ما لا يثبته هذا الدليل

تثبت العينة أن نوع مصفوفة مخصصًا بحجم معروف يُلتقط، ويُعرَّف بالاسم، ويُنسب إلى
جذر Stack مع سلسلة ملكية، وتُبوّب عليه بميزانية بايتات صارمة. ولا تثبت أن كل شكل
كومة أو كل إصدار بيئة تشغيل ينتج ضجيج بيئة التشغيل نفسه، ولا تمارس أكوامًا
قريبة من حد 500,000 عقدة. وتغطي مجموعة الوحدات خوارزميات الرسم على رسوم صغيرة
مبنية يدويًا؛ وتغطي الاختبارات الحية مسار الالتقاط على عملية حقيقية صغيرة.
وتبقى أكوام الإنتاج الكبيرة خارج النطاق المختبَر.

</div>
