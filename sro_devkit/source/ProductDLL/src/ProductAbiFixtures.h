#pragma once

#include <cstddef>

#include "support/AbiTest.h"

// ABI fixtures (support/AbiTest.h discipline; DEVKIT_INTEGRATION_STRATEGY.md §4.2:
// FIXTURE on every touched class, no STL across boundaries, BSLib n_* types only).
//
// Honest status: the fixtures below assert PRODUCT-OWNED structs only. Fixtures for
// wrapped CLIENT classes (CAlramGuideMgrWnd, CControler, CGame ...) get their
// ENSURE_SIZE/ENSURE_OFFSET values from the audited client layout the moment a product
// feature actually touches that class — never guessed, per AGENT.md §11.1/§16.
// Reference example of a filled client fixture: libs/JMX_Library/GFX/GFXMainFrame/
// src/GFXMainFrame/Controler.h (BEGIN_FIXTURE ... RUN_FIXTURE(CControler)).

namespace kito
{
    /// <summary>
    /// Product wire header for authenticated client→filter action messages (AGENT.md §8:
    /// the client sends an authenticated action identifier + validated arguments, NEVER SQL).
    /// Opcode composition per Documentation/Architecture/CLIENT_SERVER_PACKET_FLOW.md §2.4:
    /// client-originated opcodes compose as (id | 0x7000) for REQ / (id | 0xB000) for ACK.
    /// Fields are packed little-endian x86; BSLib n_* / fixed-width types only.
    /// </summary>
    struct ProductActionHeader
    {
        unsigned short MsgId;   // composed opcode (collision-checked; CLIENT_SERVER_PACKET_FLOW §3)
        unsigned short Flags;   // bit 0: authenticated session token present
        unsigned int BodySize;  // bytes following this header
        unsigned int Sequence;  // client-side sequence for ACK correlation
    };
}

// Compile-time size assertion for the product-owned struct (the only fixture we can
// truthfully pin today — verified at first real build, B-1).
namespace kito
{
    struct ProductActionHeader_Fixture
    {
        BEGIN_FIXTURE()
            ENSURE_SIZE(12) // 2 + 2 + 4 + 4, packed
        END_FIXTURE()
    };

    // compile-time check: sizeof(ProductActionHeader) == 12
    static_assert(sizeof(ProductActionHeader) == 12, "ProductActionHeader layout drifted");
    constexpr ProductActionHeader_Fixture ProductActionHeader_FixtureInstance{};
}
