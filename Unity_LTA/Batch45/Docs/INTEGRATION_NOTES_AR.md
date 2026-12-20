# Batch45 integration notes

- Builder ينشئ AurexCharacterSocialAwarenessDriver ويهيئه مع MotionStateRouter.
- أضف Reaction Profiles في Inspector أو سجّلها وقت التشغيل باستخدام RegisterProfile.
- استدعِ ReactToLoudSound أو ReactToNearbyImpact أو ReactToGreeting، أو استخدم TryReact/TryReactAt لملف مخصص.
- priority وminimumIntensity وmaximumDistance وfocusDurationSeconds وcooldownSeconds تتحكم في قبول الحدث وشدته ومداه.
- BeginConversation(partner) يبدأ متابعة المتحدث، وSetConversationTurn(true/false) يحدد هل الشخصية تتحدث أم تستمع، وEndConversation ينهي الحالة.
- الحدث الأقل أولوية لا يقطع محادثة أعلى أولوية؛ أما الاستجابة الأعلى فيمكنها إنهاء الحوار مؤقتًا ثم جذب انتباه الشخصية.
- UnityEvents جاهزة لربط الحوار والـUI وردود فعل NPC.
- أنظمة Perception/NPC هي التي تكتشف الأحداث وترسلها؛ هذا المكوّن لا ينفذ تحليل الصوت أو الرؤية أو اتخاذ القرار.
- Unity Compile وPlay Mode وAPK واختبار جهاز لم تُنفّذ.
