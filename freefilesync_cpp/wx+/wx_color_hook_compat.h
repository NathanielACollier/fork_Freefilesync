// *****************************************************************************
// * Compatibility shim for stock wxWidgets builds.                           *
// *                                                                          *
// * Bugs.txt documents a patch that adds wxColorHook/refGlobalColorHook()    *
// * to wxWidgets' wx/settings.h (used for dark-mode color contrast fixes).   *
// * Stock distro wxWidgets packages lack this API, so this header provides   *
// * the missing declarations to keep the project compiling.                  *
// *                                                                          *
// * DEVIATION: stock wxSystemSettings::GetColour() does not consult the      *
// * hook, so the grey-text contrast enhancement in darkmode.cpp is inactive. *
// * A faithful build requires the patched wxWidgets described in Bugs.txt.   *
// *****************************************************************************
#pragma once

#include <wx/settings.h> //wxSystemColour
#include <wx/colour.h>   //wxColor
#include <memory>        //std::unique_ptr

struct wxColorHook
{
    virtual ~wxColorHook() {}
    virtual wxColor getColor(wxSystemColour index) const = 0;
};

inline std::unique_ptr<wxColorHook>& refGlobalColorHook()
{
    static std::unique_ptr<wxColorHook> globalColorHook;
    return globalColorHook;
}