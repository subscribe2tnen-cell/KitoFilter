#include "KitoEventsWindow.h"
#include <BSLib/Debug.h>

#define KITO_EVT_BTN_REFRESH 10
#define KITO_EVT_BTN_CLOSE   11
#define KITO_EVT_LBL_STATUS  13

GFX_IMPLEMENT_DYNCREATE(CIFKitoEvents, CIFMainFrame)

GFX_BEGIN_MESSAGE_MAP(CIFKitoEvents, CIFMainFrame)
    ONG_COMMAND(KITO_EVT_BTN_REFRESH, &On_BtnRefresh)
    ONG_COMMAND(KITO_EVT_BTN_CLOSE, &On_BtnClose)
    ONG_CREATE()
    ONG_VISIBLE_CHANGE()
GFX_END_MESSAGE_MAP()

CIFKitoEvents::CIFKitoEvents(void)
{
    BS_DEBUG("> " __FUNCTION__);
}

CIFKitoEvents::~CIFKitoEvents(void)
{
    BS_DEBUG("> " __FUNCTION__);
}

bool CIFKitoEvents::OnCreate(long ln)
{
    BS_DEBUG("> " __FUNCTION__ "(%d)", ln);

    CIFMainFrame::OnCreate(ln);

    // Resource layout follows the verified example (IFflorian0.cpp OnCreate).
    // resinfo\kito_events.txt ships via client-resources/product/events/ (merge pipeline
    // pending — strategy §5.3). Until the pipeline exists the merge is MANUAL on a Media.pk2
    // COPY; the original pk2 is never touched (AGENT.md §4.6/§12).
    m_IRM.LoadFromFile("resinfo\\kito_events.txt");
    m_IRM.CreateInterfaceSection("Create", this);

    m_refresh_button = m_IRM.GetResObj<CIFButton>(KITO_EVT_BTN_REFRESH, 1);
    m_status_label = m_IRM.GetResObj<CIFStatic>(KITO_EVT_LBL_STATUS, 1);
    this->ShowGWnd(false);

    return true;
}

void CIFKitoEvents::OnUpdate()
{
    // DevKit guidance: no heavy per-frame work on this path (FULL_REPOSITORY_AUDIT §3).
    // Intended use: refresh the visible status label only when a pending ACK arrived.
}

void CIFKitoEvents::On_BtnRefresh()
{
    BS_DEBUG("> " __FUNCTION__);

    // TODO(AUTO-011/EVT-*) real flow — Native Client UI → Client Action/Packet →
    // DuckSoup → GameServer/ShardManager → DB → Result → Native Client UI (AGENT.md §8):
    //   1. compose authenticated action packet via ClientNet NEWMSG/SENDMSG + CMsgStreamBuffer
    //      (opcode composed as (id | 0x7000), collision-checked per CLIENT_SERVER_PACKET_FLOW §3)
    //   2. correlation Sequence stored for the (id | 0xB000) ACK
    //   3. ACK handler updates m_status_label
    // Until implemented this handler MUST NOT pretend success — status label unchanged.
}

void CIFKitoEvents::On_BtnClose()
{
    BS_DEBUG("> " __FUNCTION__);
    this->ShowGWnd(false);
}

int CIFKitoEvents::OnVisibleStateChange(int a1, int a2)
{
    BS_DEBUG("> " __FUNCTION__ "(%d, %d)", a1, a2);
    return CIFMainFrame::OnVisibleStateChange(a1, a2);
}
