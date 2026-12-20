# LTA Character Batch48 — Interaction Outcome Reactions

Batch48 adds a response layer after contextual world interactions:

- Profiles can be configured per interaction type (door, pickup, phone, dialogue, vehicle entry, shop counter, etc.).
- Separate responses exist for success, failure, blocked, cancelled and interrupted results.
- Each result can choose a distinct social gesture and facial expression, with its own duration and intensity.
- The character can keep looking at the interactable while reacting.
- Optional audio clips can be assigned per result.
- Success and cancellation are subscribed automatically to the animation action bridge lifecycle.
- Gameplay can explicitly report failure or blocked outcomes (for example a locked door or denied vehicle entry).
- Runtime RegisterProfile/UnregisterProfile is supported, and event subscriptions are safely restored after component re-enable.

This is a presentation/feedback layer only. It does not open doors, grant inventory items or execute world gameplay actions itself.
