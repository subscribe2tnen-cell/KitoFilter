#pragma once

#include "IFMainFrame.h"

// First product window (DEVKIT_INTEGRATION_STRATEGY.md §5.1: Main Menu "Events" entry →
// native window). Pattern mirrors DevKit_DLL/src/examples/IFflorian0.* — the audited,
// example-verified reuse path. AGENT.md §8/§21.6: no decorative UI — every control ships
// with a real handler, packet, server-side allowlist and audit path; until those land,
// this window is a SKELETON and its handlers only log (no fake success).
//
// Resource: resinfo\kito_events.txt — authored under client-resources/product/events/
// resinfo/ and merged into a COPY of Media.pk2 by the resource pipeline (strategy §5.3,
// not built yet). Visuals normal/hover/pressed + TextData entries are catalog rows
// (FEATURE_TO_CLIENT_RESOURCE_MATRIX.md).

class CIFKitoEvents : public CIFMainFrame
{
    GFX_DECLARE_DYNCREATE(CIFKitoEvents)
    GFX_DECLARE_MESSAGE_MAP(CIFKitoEvents)

public:
    CIFKitoEvents(void);
    ~CIFKitoEvents(void);

    bool OnCreate(long ln) override;
    void OnUpdate() override;

private:
    void On_BtnRefresh();   // TODO(AUTO-011/EVT-*): request current event register from filter
    void On_BtnClose();

    int OnVisibleStateChange(int a1, int a2);

private:
    CIFButton* m_refresh_button;
    CIFStatic* m_status_label;
};
