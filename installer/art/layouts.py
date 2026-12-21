"""The panel's layouts. Each is a piece of the board seen at `zoom`: the
prints are board sizes (a photo at most 160 x 100 inside its 4 px border, a
note 136 x 86) and their pins, borders and shadows are scaled with them, so a
pin is as large beside its print as on the board. A print's centre is in the
panel's 202 x 386 at 100 %; its turn is in degrees, anticlockwise, no more
than the board turns its prints. Prints are drawn in order and kept clear of
the pins of those under them; `rail` draws the frame's bottom rail.
"""

LAYOUTS = {
    # The first art: three prints down the panel over the bottom rail.
    "shipped": dict(zoom=1, rail=True, prints=[
        dict(scene="hills", cx=96, cy=96, w=136, h=92, turn=1.2, pin="terracotta"),
        dict(scene="note", cx=110, cy=204, w=124, h=86, turn=-1.0, pin="sage"),
        dict(scene="sea", cx=92, cy=302, w=104, h=78, turn=0.6, pin="sand"),
    ]),
    # A chart with a chat pinned over its corner, low on the felt.
    "A": dict(zoom=1.05, rail=False, prints=[
        dict(scene="chart", cx=94, cy=236, w=168, h=108, turn=-1.3, pin="sand"),
        dict(scene="chat", cx=150, cy=306, w=84, h=108, turn=1.6, pin="terracotta"),
    ]),
    # Code, a list and a chat, each pinned a little over the last.
    "B": dict(zoom=0.95, rail=False, prints=[
        dict(scene="code", cx=90, cy=200, w=168, h=108, turn=-0.8, pin="graphite"),
        dict(scene="checklist", cx=132, cy=270, w=128, h=108, turn=1.2, pin="sage"),
        dict(scene="chat", cx=60, cy=318, w=84, h=108, turn=-1.5, pin="terracotta"),
    ]),
    # A note card, and code pinned large over its foot.
    "C": dict(zoom=1.2, rail=False, prints=[
        dict(scene="note", cx=82, cy=230, w=136, h=86, turn=1.4, pin="terracotta"),
        dict(scene="code", cx=114, cy=300, w=148, h=108, turn=-1.0, pin="sand"),
    ]),
}
