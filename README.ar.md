<div dir="rtl" align="right">

<p align="center"><img src="assets/negative-mark.svg" alt="Negative" width="72" height="72"></p>

# Vestige

**تشخيص انحدارات الاحتفاظ بالذاكرة (heap) وبوّابات ميزانية في CI لتطبيقات .NET على Linux.**

[English](README.md) | **العربية**

[![.NET](https://img.shields.io/badge/.NET-10-512bd4?style=for-the-badge&logo=dotnet&logoColor=white&labelColor=1b1f27)](https://dotnet.microsoft.com/)
[![Linux](https://img.shields.io/badge/LINUX-x86__64-58a6ff?style=for-the-badge&logo=linux&logoColor=0b0d10&labelColor=1b1f27)](#القيود)
[![CI](https://github.com/Sifr-Dev/Vestige/actions/workflows/ci.yml/badge.svg)](https://github.com/Sifr-Dev/Vestige/actions/workflows/ci.yml)

> المستودع هو `Sifr-Dev/Vestige`. التجميعة (assembly) ومعرّف حزمة NuGet وأمر
> الأداة هي `Vestige` / `vestige`؛ ولا تُحفظ أي أسماء سابقة.

## نظرة عامة

Vestige أداة .NET CLI تلتقط لقطات (snapshots) للذاكرة عبر EventPipe، وتقارن
البايتات المحتجزة وعدد الكائنات حسب النوع بين لقطتين، وتخرج بقيمة غير صفرية
عند تجاوز ميزانية مُعدّة. تضيف الأداة الاحتفاظ حسب نوع الجذر (root kind)
ومسار الملكية (ownership path)، حتى تستطيع بوّابة CI أن تقول أي جذر وأي نوع
نما، لا مجرد أن إجمالي البايتات زاد. هي مكمّلة لأدوات جمع الذاكرة؛ ولا تُغني عن
`dotnet-gcdump` أو عارض heap.

## الإمكانات الحالية

- **التقاط لقطات مُصدَّرة بإصدار عبر جلسة EventPipe حقيقية**، بمدة محدودة
  وإمكانية إلغاء. الإثبات: `src/Vestige/HeapCapture.cs`،
  `tests/Vestige.Tests/CaptureIntegrationTests.cs`
  (`RealEventPipeCaptureProducesAUsableSnapshot`).
- **مقارنة الأنواع بالإصدار 1** للفروقات الموجبة في البايتات المحتجزة، مع
  ترتيب حتمي وقائمة سماح وبوّابة ميزانية صارمة "أكبر من".
  الإثبات: `src/Vestige/DiffReport.cs`،
  `tests/Vestige.Tests/DiffReportTests.cs::ReportsPositiveDeltasInStableOrder`،
  `::BudgetIsStrictlyGreaterThanTheConfiguredLimit`.
- **الاحتفاظ بالوصول من الجذور والحصرية عبر المهيمن (dominator) حسب نوع الجذر**
  (لقطات الإصدار 2)، مع `--by-root-kind` و`--fail-over-root-kind`. لقطة
  بالإصدار 1 تخرج بالقيمة 2 بدل الإبلاغ عن فرق صفري كاذب.
  الإثبات: `src/Vestige/RetentionGraph.cs`، `src/Vestige/RootKinds.cs`،
  `tests/Vestige.Tests/RetentionGraphTests.cs`،
  `tests/Vestige.Tests/DiffReportTests.cs`
  (`RootKindComparisonRequiresTwoRootAnalyzedSnapshots`).
- **دليل الملكية** (لقطات الإصدار 3): الاحتفاظ مقسّم حسب نوع الجذر والنوع
  المحتجز، مع سلسلة حتمية لأقصر مسار مرصود من أسماء الأنواع. البوّابتان
  `--by-ownership` و`--fail-over-ownership` تتحكمان به.
  الإثبات: `src/Vestige/HeapGraphBuilder.cs`،
  `tests/Vestige.Tests/OwnershipRetentionTests.cs`.
- **تحقق صارم من اللقطات** يرفض الأنواع المكرّرة والقيم السالبة والإصدارات غير
  المدعومة وإجماليات الملكية غير المتسقة والأعماق المستحيلة بدل إصلاحها.
  الإثبات: `tests/Vestige.Tests/DiffReportTests.cs::MalformedSnapshotsAreRejected`،
  `tests/Vestige.Tests/OwnershipRetentionTests.cs`.
- **أداة .NET مُحزَّمة** يعرض أمرها المثبّت البوّابات؛ يثبّت CI الأداة المحزّمة
  ويشغّل فحص ميزانية فاشلًا وآخر ناجحًا.
  الإثبات: `.github/workflows/ci.yml` (وظيفة `package`)،
  `src/Vestige/Vestige.csproj`.

## التثبيت والإعداد

يتطلب .NET 10 SDK (يثبّت `global.json` الإصدار `10.0.100` مع
`latestFeature`). تُستعاد التبعيات من مصادر الحزم المثبّتة.

```sh
git clone https://github.com/Sifr-Dev/Vestige.git
cd Vestige
dotnet restore tests/Vestige.Tests/Vestige.Tests.csproj --locked-mode
dotnet build src/Vestige/Vestige.csproj -c Release
```

لتثبيت الأداة كأداة .NET عامة من الحزمة المحزّمة محليًا:

```sh
dotnet pack src/Vestige/Vestige.csproj -c Release -o artifacts
dotnet tool install Vestige --version 0.2.0 --add-source ./artifacts
dotnet vestige --help
```

`global.json` يثبّت SDK، و`Directory.Packages.props` يدير إصدارات الحزم
مركزيًا، و`packages.lock.json` يثبّتها للاستعادة الحتمية.

## البدء السريع

```sh
dotnet test tests/Vestige.Tests/Vestige.Tests.csproj

dotnet run --project src/Vestige -- \
  diff baseline.json candidate.json --fail-over 1048576

dotnet run --project src/Vestige -- \
  diff baseline.json candidate.json --by-root-kind --fail-over-root-kind 262144

dotnet run --project src/Vestige -- \
  diff baseline.json candidate.json --by-ownership --fail-over-ownership 262144

dotnet run --project src/Vestige -- \
  capture --pid <process-id> --output snapshot.json --duration 2000 --root-analysis

dotnet run --project src/Vestige -- \
  capture --pid <process-id> --output snapshot.json --duration 2000 --ownership-paths
```

`--root-analysis` يطبع الإجماليات القابلة للوصول والاحتفاظ الحصري حسب نوع
الجذر وأكبر 20 جذرًا حصريًا ومسارات جذور حتمية إلى stderr، ويكتب لقطة بالإصدار
2. أما `--ownership-paths` فيستلزم `--root-analysis` ويكتب لقطة بالإصدار 3
تحوي سلسلة ملكية تمثيلية واحدة لكل مجموعة (نوع جذر، نوع محتجز).

`--fail-over <bytes>` يخرج بالقيمة 1 فقط عندما يكون الإجمالي الموجب **أكبر من**
الميزانية. و`--allow <type>` يستثني نوعًا من المقارنة.

## الاستخدام

### سير عمل نموذجي في CI

1. التقط لقطة أساس (baseline) من تشغيل مرجعي للمهمة نفسها.
2. التقط لقطة مرشّحة (candidate) من التشغيل الحالي.
3. شغّل `vestige diff` مع الميزانية المناسبة، وافشل البناء عندما تتجاوزها.

لأن التقاط العملية نفسها مرتين ليس عملية متطابقة (idempotent)، قارن تشغيلين
منفصلين لنفس الحمل، لا عمليتين حيّتين في اللحظة نفسها.

### القراءة والفهم

- جدول الأنواع: `Type | Before bytes | After bytes | Delta bytes | Delta objects`.
- جدول أنواع الجذور: `Root kind | Before bytes | …` مع دلالة `RootKinds`.
- جدول الملكية: `Ownership | Root kind | Type | … | Evidence path`، ومسار
  الدليل يُعرض بصيغة `Handle -> A`.

الفروقات السلبية لا تُعد انحدارات، لكن إجمالي البايتات الموجب هو ما تحكم عليه
بوّابة `--fail-over`.

## مرجع الأوامر والواجهة

```text
Usage: vestige diff <baseline.json> <candidate.json> [--fail-over <bytes>] [--allow <type>] [--by-root-kind [--fail-over-root-kind <bytes>]] [--by-ownership [--fail-over-ownership <bytes>]]
       vestige capture --pid <process-id> --output <snapshot.json> [--duration <milliseconds>] [--root-analysis] [--ownership-paths]
```

| الأمر / الخيار | المعنى |
| --- | --- |
| `diff <baseline> <candidate>` | مقارنة لقطتين |
| `--fail-over <bytes>` | الخروج بـ 1 عند تجاوز إجمالي البايتات الموجب للميزانية |
| `--allow <type>` | استثناء نوع من المقارنة (قابل للتكرار) |
| `--by-root-kind` | مقارنة الاحتفاظ الحصري حسب نوع الجذر (يتطلب الإصدار 2+) |
| `--fail-over-root-kind <bytes>` | ميزانية نوع الجذر (يستلزم `--by-root-kind`) |
| `--by-ownership` | مقارنة الملكية حسب (نوع الجذر، النوع) (يتطلب الإصدار 3) |
| `--fail-over-ownership <bytes>` | ميزانية الملكية (يستلزم `--by-ownership`) |
| `capture --pid <id> --output <file>` | التقاط لقطة من عملية حيّة |
| `--duration <ms>` | مدة الالتقاط، 1 مللي ثانية إلى 5 دقائق، الافتراضي 1000 |
| `--root-analysis` | تحليل الوصول والجذور، وكتابة الإصدار 2 |
| `--ownership-paths` | مسارات الملكية، ويكتب الإصدار 3 (يستلزم تحليل الجذور) |

رموز الخروج: `0` نجاح، `1` تجاوز ميزانية، `2` خطأ إدخال أو لقطة أو بيئة.

### أنواع الجذور المثبّتة

| القيمة | الاسم |
| --- | --- |
| 0 | `Stack` |
| 1 | `Finalizer` |
| 2 | `Handle` |
| 3 | `Older` |
| 4 | `SizedRef` |
| 5 | `Overflow` |

هذه القيم تحاكي `GCRootKind` في TraceEvent كي تبقى اللقطة مستقرة.

### صيغة اللقطة

تحوي اللقطة كائنًا واحدًا فيه `version` و`types`، وإضافةً اختيارية
`rootKindRetention` (الإصدار 2+) و`ownershipRetention` (الإصدار 3). مثال
بالإصدار 3:

```json
{
  "version": 3,
  "types": [{ "name": "A", "retainedBytes": 10, "objectCount": 1 }],
  "rootKindRetention": [{ "kind": 2, "retainedBytes": 100, "objectCount": 1 }],
  "ownershipRetention": [
    {
      "kind": 2,
      "type": "A",
      "retainedBytes": 100,
      "objectCount": 1,
      "rootCount": 1,
      "evidence": { "path": ["Handle", "A"], "depth": 0, "truncated": false }
    }
  ]
}
```

حدود التحقق: الإصدارات المدعومة من 1 إلى 3، وبحد أقصى 1,000,000 نوع و250,000
مجموعة ملكية، وطول اسم النوع 4096 حرفًا، و256 خطوة كحد أقصى لمسار الدليل،
وملف إدخال بحد أقصى 256 MiB.

## البنية والتنفيذ

```text
src/Vestige
  Program.cs             CLI parsing and command dispatch
  HeapCapture.cs         EventPipe session and snapshot collection
  HeapGraphBuilder.cs    object graph, references and ownership paths
  RetentionGraph.cs      reachability, dominators and exclusive retention
  RootKinds.cs           pinned mapping to the TraceEvent GCRootKind enum
  HeapSnapshot.cs        versioned snapshot model and validation
  DiffReport.cs          type, root-kind and ownership comparisons
  ReportFormat.cs        human and signed output rendering
tests/Vestige.Tests        unit, validation and live-capture integration suites
samples/AllocationWorkload  bounded fixture used by capture tests
```

## التحقق

نُفِّذت الأوامر التالية في 2026-11-29 على Linux x86-64 مع .NET SDK 10.0.114:

```sh
dotnet restore tests/Vestige.Tests/Vestige.Tests.csproj --locked-mode
dotnet test tests/Vestige.Tests/Vestige.Tests.csproj --no-restore --nologo
dotnet build src/Vestige/Vestige.csproj --no-restore -c Release
dotnet pack src/Vestige/Vestige.csproj --no-restore -c Release -o artifacts
dotnet tool install Vestige --version 0.2.0 --add-source ./artifacts
dotnet vestige --help
```

النتيجة المرصودة: **نجاح 47 اختبارًا، 0 فشل، 0 تخطٍّ** (11 ثانية)، وبناء
Release نظيف، وحزمة أداة `Vestige.0.2.0.nupkg` تُثبَّت وتعرض الأمر `vestige`.
تشمل الحزمة الاختبارية التقاطات EventPipe حقيقية للحمل المحدود
`samples/AllocationWorkload`، ودورات ذهاب وإياب للإصدارات 1/2/3، وبوّابات نوع
الجذر والملكية، ورفض المستندات المشوّهة، وفحوص الحتمية.

إضافةً إلى ذلك، يحزّم CI الأداة ويثبّتها من مصدر الحزمة المحلي ويتحقق من أن
`--by-root-kind` يفشل فوق الميزانية وينجح تحتها.

## استكشاف الأخطاء وإصلاحها

- **`--by-root-kind requires snapshots captured with --root-analysis`**: أعد
  التقاط اللقطتين مع `--root-analysis` (أو `--ownership-paths`).
- **`--by-ownership requires snapshots captured with --ownership-paths`**:
  مقارنة الملكية تحتاج لقطتي إصدار 3. أعد الالتقاط مع `--ownership-paths`.
- **`ServerNotAvailableException`**: العملية المستهدفة لا تشغّل تشخيصات .NET
  القابلة للاتصال. تحقق من معرّف العملية ومن أن التطبيق يعمل، وأن متغيرات
  التشخيص ليست معطّلة.
- **`Capture duration must be between 1 ms and 5 minutes`**: عدّل `--duration`.
- **`The snapshot exceeds the 256 MiB input limit`**: اللقطة أكبر من الحد
  المقبول؛ قلّل الحمل المرصود أو قسّمه.
- **فشل الاستعادة في وضع `--locked-mode`**: تغيّر ملف القفل أو الحزم؛ أعد
  الاستعادة دون `--locked-mode` لتحديث `packages.lock.json`، وراجع الفرق قبل
  الالتزام.
- **اسم نوع مكرّر أو قيمة سالبة**: هذا رفض متعمّد، وليس خطأً في الأداة. أصلح
  مصدر اللقطة بدل تعديل الملف يدويًا.

## القياسات

لا توجد قياسات أداء منشورة. قياسات الحمل في الملاحظات السابقة كانت التقاطات
مفردة لحمل اصطناعي، وليست قياسات مضبوطة، ولا تُقدَّم كادعاءات أداء.

## القيود

- Linux فقط. توزيع NativeAOT يستهدف RID صريحًا هو `linux-x64` ويوثّق متطلب
  glibc؛ ولا تُدَّعى RIDs أخرى.
- جمع اللقطة قد يفرض جمعًا كاملًا للقمامة (full GC). ليست أداة تحليل أداء
  إنتاجية بلا كلفة.
- الاحتفاظ الحصري ومجموعات الملكية تستخدم بايتات الكائنات السطحية، لا الحجم
  الانتقالي العميق.
- إجماليات أنواع الجذور حد أدنى: الكائنات المشتركة عبر مراجع لا يهيمن عليها
  جذر واحد حصريًا تُستثنى.
- دليل الملكية يسجّل **سلسلة واحدة** مرصودة لكل مجموعة، تُختار كالأقصر ثم
  الأصغر ترتيبيًا باسم النوع. هو خيط للبحث، لا إحصاء لكل المسارات.
- السلسلة المسجّلة تتبع روابط الأب بالبحث بالعرض (breadth-first)، وليست
  بالضرورة مسار المهيمن القانوني لدى جامع القمامة.
- `--ownership-paths` يكلّف CPU أكثر من `--root-analysis`.
- التقاط العملية الحيّة نفسها مرتين ليس متطابقًا؛ قارن تشغيلين منفصلين لنفس
  الحمل لبوّابة انحدار.
- قد تحوي اللقطات أسماء أنواع حساسة؛ راجعها قبل النشر.
- ليست بديلًا عن `dotnet-gcdump` أو `PerfView` أو عارض heap كامل.

## خارطة الطريق (غير منفّذة)

- تحزيم NativeAOT يتجاوز RID الموثّق `linux-x64`.
- إسناد الحجم العميق إضافةً إلى البايتات السطحية.
- أدلة ملكية متعددة المسارات وترتيب تحت الجذر.
- التقاط أساس آلي في سير عمل CI.
- خلفيات التقاط متعددة المنصات.

## الترخيص

**لا يُمنح أي ترخيص.** لا يحتوي هذا المستودع على ملف `LICENSE` ولا على أي بيان
آخر — بيانات وصفية أو شارة أو ملاحظة إصدار أو بيان حزمة — يمنح حقوق إعادة
الاستخدام. جميع الحقوق محفوظة لصاحب حقوق النشر: النسخ أو التعديل أو إعادة
التوزيع أو الترخيص من الباطن لهذا الكود يتطلب إذنًا كتابيًا. على وجه الخصوص،
هذا المشروع ليس مرخّصًا بـ MIT حتى لو أظهرته قائمة مجلدات أو ماسح أو مُجمّع
على هذا النحو.

---

[English README](README.md) · [Negative](https://github.com/Sifr-Dev)

</div>
