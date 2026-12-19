# Batch39 integration notes

- يقوم Builder بإنشاء BalanceDriver وMotionStateRouter ويربطهما بأنظمة الشخصية السابقة.
- يهيئ BalanceDriver على upperBody ويكتشف Hips/Pelvis تلقائيًا إذا وجد الاسم المناسب؛ يمكن ربطه يدويًا من Inspector.
- يجب على Player Motor استدعاء SetLocomotionState كل إطار أو عند تغير الحالة، مع السرعة الأفقية والرأسية وحالة الأرض والركض والانحناء والسباحة.
- إذا لم يكن هناك مصدر خارجي للحركة، يمكن استخدام UseAutomaticMovementSampling؛ يقرأ CharacterController أو حركة Root Transform.
- SetGroundNormal يمرر سطح الأرض/ميل المنحدر. كما يرسل نظام Loadout وزن الخانات المجهزة تلقائيًا إلى BalanceDriver عبر قيمة carriedLoad01 لكل عنصر، ويمكن ضبطها من Inspector.
- ReportLanding يرسل قوة الهبوط إلى ImpactResponseDriver، الذي ينبه BalanceDriver لمرحلة استعادة الاتزان.
- يمكن إرسال حالات التصويب والتفاعل والإيماءات ووضع اليد ونقطة النظر ومخارج الكلام وحالة الصحة والتحمل والبيئة عبر نفس Router.
- لا يستبدل Router نظام الحركة ولا ينشئ صحة/تحملًا من تلقاء نفسه؛ يستقبل قيم Gameplay الفعلية من الأنظمة الموجودة.
- لا Unity Compile أو Play Mode أو APK أو اختبار جهاز حتى الآن.
