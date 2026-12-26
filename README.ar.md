<div dir="rtl" align="right">

<p align="center"><img src="assets/brand/product.svg" alt="Vestige" width="64" height="64"></p>

# Vestige

[English](README.md) | **العربية**

[![.NET](https://img.shields.io/badge/.NET-10-512bd4?style=for-the-badge&logo=dotnet&logoColor=white&labelColor=1b1f27)](https://dotnet.microsoft.com/)
[![Linux](https://img.shields.io/badge/LINUX-x86__64-58a6ff?style=for-the-badge&logo=linux&logoColor=0b0d10&labelColor=1b1f27)](#المنصة-والتشغيل)
[![CI](https://github.com/Sifr-Dev/Vestige/actions/workflows/ci.yml/badge.svg)](https://github.com/Sifr-Dev/Vestige/actions/workflows/ci.yml)
[![License: MIT](https://img.shields.io/badge/LICENSE-MIT-c5d1d2?style=for-the-badge&labelColor=1b1f27)](LICENSE)

Vestige أداة سطر أوامر لـ .NET تكشف تراجع الاحتفاظ بالذاكرة في الكومة المُدارة
على لينكس. تتصل بعملية CoreCLR قيد التشغيل عبر EventPipe، وتلتقط لقطة للكومة،
ثم تقارن لقطتين بالبايتات السطحية المحتفَظ بها وعدد الكائنات. تحدد أنت ميزانية،
وعلى أساسها تنجح المقارنة أو تفشل. وعند فشل الميزانية يسمّي التقرير النوع الذي
نما، ومع تحليل الجذور يذكر نوع الجذر وسلسلة ملكية مرصودة تصل إليه.

تكمّل `dotnet-gcdump` ولا تحل محله.

## لمن هذه الأداة

الأداة موجهة إلى مهندسي .NET الذين يحتاجون بوّابة ذاكرة قابلة للتكرار في CI، أو
جوابًا سريعًا عن سؤال «أي نوع نما بين هذين التشغيلين؟» دون فتح عارض كومة كامل.

- فرق المنصات والخدمات التي تشغّل .NET 10 على لينكس وتريد أن يفشل البناء عندما
  يتجاوز حمل معروف ميزانيته.
- من يحقق في تسرّب مشتبه به ولديه لقطتان، ويحتاج النوع النامي ونوع جذره وبداية
  مسار الملكية قبل اللجوء إلى محلل كومة كامل.
- من يريد لقطة JSON نصية بمخطط موثّق بدل ملف ثنائي.

## المنصة والتشغيل

لينكس x86_64 مع عملية CoreCLR على .NET 10. تستهدف الأداة `net10.0`، ويثبّت
`global.json` إصدار SDK عند `10.0.100` مع `latestFeature`. يعتمد الالتقاط على قناة
IPC التشخيصية في CoreCLR، لذلك لا تُعد عملية NativeAOT أو عملية معطّلة التشخيص
هدفًا للالتقاط. لا تدّعي الأداة دعم أنظمة أو معماريات أو أُطر تشغيل أخرى.

## التثبيت من المصدر

```sh
git clone https://github.com/Sifr-Dev/Vestige.git
cd Vestige
dotnet restore tests/Vestige.Tests/Vestige.Tests.csproj --locked-mode
dotnet build src/Vestige/Vestige.csproj -c Release
```

شغّلها من مخرجات البناء:

```sh
./src/Vestige/bin/Release/net10.0/vestige --help
```

حزمة الأداة مُتحقَّق منها أيضًا. تُثبَّت في بيان أدوات محلي وتوفّر الأمر `vestige`:

```sh
dotnet pack src/Vestige/Vestige.csproj -c Release -o artifacts
dotnet new tool-manifest
dotnet tool install vestige-cli --version 0.2.0 --add-source ./artifacts --ignore-failed-sources
dotnet vestige --help
```

تضمّن الحزمة هذا الملف وترخيص MIT. الأداة غير منشورة على NuGet؛ مصدر الحزمة
المحلي هو مسار التثبيت.

## البدء السريع

يتضمن المستودع `samples/RetentionLeak`، وهو عملية تستطيع الاحتفاظ بعدد معروف من
السجلات العريضة داخل مصفوفة مرتبطة بجذر ثابت. ابنِ المشروعين، والتقط أساسًا بلا
سجلات، ثم مرشّحًا يحمل 65,536 سجلًا، وقارن.

```sh
dotnet build src/Vestige/Vestige.csproj -c Release
dotnet build samples/RetentionLeak/RetentionLeak.csproj -c Release

samples/RetentionLeak/bin/Release/net10.0/RetentionLeak --records 0 --hold 120 &
baseline=$!
sleep 1
./src/Vestige/bin/Release/net10.0/vestige capture \
  --pid "$baseline" --output baseline.json --duration 2000 --ownership-paths
kill "$baseline"

samples/RetentionLeak/bin/Release/net10.0/RetentionLeak --records 65536 --hold 120 &
candidate=$!
sleep 1
./src/Vestige/bin/Release/net10.0/vestige capture \
  --pid "$candidate" --output candidate.json --duration 2000 --ownership-paths
kill "$candidate"

./src/Vestige/bin/Release/net10.0/vestige diff baseline.json candidate.json \
  --by-ownership --fail-over 4194304
echo "exit $?"
```

يكتب `capture` تحليل الجذور إلى stderr ويكتب اللقطة إلى ملف الخرج. الحكم في
`diff`. هنا تفشل ميزانية أربعة ميبيبايت بفارق 96 بايت:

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

ارفع الميزانية فوق الزيادة المقاسة فتمر المقارنة نفسها:

```sh
./src/Vestige/bin/Release/net10.0/vestige diff baseline.json candidate.json \
  --by-ownership --fail-over 8388608
echo "exit $?"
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

صف `System.TimeSpan` ضجيج من إطار التشغيل في عمليتين منفصلتين. أما المصفوفة
المسرّبة فهي الصف المقصود: النوع ونوع الجذر والسلسلة كلها مذكورة.

## معنى المقارنة

كل صف نوع يغطي نوعًا موجودًا في إحدى اللقطتين. `Before bytes` و`After bytes` هما
مجموع الأحجام السطحية لكل الكائنات الحية من ذلك النوع. لا تُطبع إلا الفروقات
الموجبة، مرتبة حسب فرق البايتات ثم الاسم. و`Retained-byte increase` هو مجموع تلك
الفروقات الموجبة. النوع الذي انكمش لا يظهر ولا يعوّض نوعًا نما، لذلك الرقم المطبوع
إجمالي تراجع لا صافي تغيّر في الكومة.

يخرج `--fail-over N` بالرمز 1 فقط عندما يكون الإجمالي أكبر تمامًا من `N`.
التساوي يمر. و`--allow <type>` يستثني نوعًا من الطرفين قبل المقارنة.

جدول أنواع الجذور يطبّق القاعدة نفسها على الاحتفاظ الحصري بالمهيمن: البايتات
السطحية التي يهيمن عليها حصريًا جذور من نوع واحد. الكائنات المشتركة بين جذور لا
يهيمن عليها جذر واحد حصريًا تُستثنى، لذلك إجماليات أنواع الجذور حد أدنى.

جدول الملكية يقسّم ذلك الاحتفاظ حسب نوع الجذر والنوع المحتفَظ به، ويضيف أقصر
سلسلة ملكية مرصودة في اللقطة المرشّحة. السلسلة دليل من كائن تمثيلي واحد وليست
إحصاء لكل المسارات. تتطلب `--by-ownership` لقطات بالإصدار 3، وتتطلب
`--by-root-kind` لقطات بالإصدار 2 أو أحدث. أما لقطة الإصدار 1 فتخرج بالرمز 2 بدل
الإبلاغ عن فرق صفري كاذب.

اللقطة مُصدَّرة بإصدار. يكتب `capture` الإصدار 1 افتراضيًا، والإصدار 2 مع
`--root-analysis`، والإصدار 3 مع `--ownership-paths`. وكل إصدار لاحق يحتفظ بحقول
الإصدارات السابقة وبمعناها.

رموز الخروج: `0` نجاح، `1` تجاوز ميزانية، `2` خطأ إدخال أو لقطة أو التقاط.

## ما لا تفعله الأداة

- لا تحلل التخصيصات. لا أحداث تخصيص ولا مواقع تخصيص ولا مكدسات استدعاء.
- لا تقدّم نصائح لضبط جامع القمامة. فهي تقيس الاحتفاظ لا إعدادات GC.
- لا تحسب الحجم العميق أو الانتقالي. البايتات سطحية.
- لا تميّز الكائنات الفردية ولا تقارن العناوين بين لقطتين.
- لا ترى الذاكرة الأصلية أو مكدسات الخيوط أو شيفرة JIT أو المقابض أو ما خارج
  الكومة المُدارة.
- لا تقرأ ملفات `.gcdump` ولا ترسم مخطط كومة.
- لا تدعم أو تختبر ويندوز أو ماك أو ARM أو أهدافًا غير x86_64.
- لا تلتقط عمليات NativeAOT أو العمليات المعطّلة التشخيص.
- لا تنشئ لقطة الأساس تلقائيًا في CI. تلتقط الأساس والمرشّح وتمرر الملفين إلى
  `diff`.

## الحدود

تفعيل `GCHeapSnapshot` يفرض جمع قمامة كاملًا من الجيل الثاني في العملية الهدف.
يتناسب التوقف وحجم الأحداث مع الكومة الحية. الرسم محدود بـ 500,000 عقدة
و2,000,000 حافة، والكومة الأكبر تفشل بدل إنتاج لقطة ناقصة. حد إدخال اللقطة
256 MiB. والتقاط العملية الحية نفسها مرتين ليس عملية متطابقة؛ قارن تشغيلين لنفس
الحمل.

القائمة الكاملة، بما فيها متطلبات الصلاحيات وما يخفيه فرق الأنواع، في
[docs/limits.md](docs/limits.md).

## التوثيق

- [البنية](docs/architecture.md): جلسة EventPipe، وصيغة اللقطة، وخوارزمية الفرق.
- [التحقق](docs/verification.md): مجموعة الاختبارات، وأدلة العينة، وفحص الحزمة.
- [الحدود](docs/limits.md): المنصات، والصلاحيات، وكلفة الالتقاط، وما لا يراه
  التقرير.
- [التوثيق بالعربية](docs/ar/): الوثائق العميقة نفسها مترجمة.

## التحقق

يشغّل `dotnet test` سبعة وأربعين اختبارًا: صفر فشل، صفر تخطٍّ، في 11 ثانية على
.NET SDK 10.0.114، لينكس x86_64. تشمل الحزمة اختبارات وحدات لخوارزميات المهيمن
والملكية، والتحقق من اللقطات ودورات الإصدارات، وثلاثة التقاطات EventPipe حقيقية
لـ `samples/AllocationWorkload`. بناء Release بلا تحذيرات ولا أخطاء. وحزمة
`vestige-cli.0.2.0.nupkg` تُثبَّت في بيان أدوات محلي وتوفّر الأمر `vestige`.
النص الكامل في [docs/verification.md](docs/verification.md).

<p align="center"><picture><source media="(prefers-color-scheme: light)" srcset="assets/brand/lockup-horizontal-light.svg"><img src="assets/brand/lockup-horizontal-dark.svg" alt="Sifr" width="240"></picture><br><sub><a href="https://salahi.dev/work/vestige">Vestige</a> · part of <a href="https://salahi.dev">Sifr</a></sub></p>

## الترخيص

MIT. راجع [LICENSE](LICENSE).

حقوق النشر (c) 2026 Mohamed Abdullah Salahi.

</div>
