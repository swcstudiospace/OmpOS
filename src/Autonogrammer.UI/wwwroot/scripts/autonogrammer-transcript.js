// Focus support for SessionView's "Show earlier messages". After earlier messages are added, focus moves to the first of them, so a keyboard or
// screen reader user continues reading where the new content starts instead of being left on a control that moved.

export function focusFirstBlock(container) {
  const first = container?.firstElementChild;
  if (first === null || first === undefined) {
    return false;
  }

  if (!first.hasAttribute("tabindex")) {
    first.setAttribute("tabindex", "-1");
  }

  first.focus();
  return true;
}

// Scroll support for the Planner panel's step click (Phase 99-05): the transcript scrolls to the plan block the step
// belongs to and focus moves to it, so a keyboard or screen reader user continues from that block. The position is
// the block's place among the rendered blocks, which are the container's children in order.

export function scrollToBlock(container, position) {
  const block = container?.children?.[position];
  if (block === null || block === undefined) {
    return false;
  }

  if (!block.hasAttribute("tabindex")) {
    block.setAttribute("tabindex", "-1");
  }

  block.scrollIntoView({ block: "start" });
  block.focus({ preventScroll: true });
  return true;
}
