# Batch44 integration notes

- Builder ينشئ AurexCharacterContextInteractionDriver بعد MotionStateRouter وInteractionBridge وHandPose، ثم يهيئه بهذه المراجع.
- أضف Profile لكل نوع تفاعل إلى Inspector أو سجّله عبر RegisterProfile.
- BeginInteraction(id, target) يستخدم Transform وReachBridge؛ BeginInteractionAt(id, point) يستخدم نقطة عالمية.
- اجعل requireReach=false لتفاعلات حوار/تلفون لا تحتاج إلى مد الذراع.
- يمكن ضبط اليد الأساسية والمساندة، وضعية كل يد، النظرة والإيماءة الافتتاحية لكل Profile.
- استدعِ MarkPerforming بعد نجاح الوصول، ثم SetProgress أثناء تشغيل الفعل، وبعدها CompleteInteraction أو CancelInteraction.
- UnityEvents جاهزة لتحديث أشرطة التقدم والـUI وعمليات الحفظ والـGameplay.
- Unity Compile وPlay Mode وAPK واختبار جهاز لم تُنفّذ.
