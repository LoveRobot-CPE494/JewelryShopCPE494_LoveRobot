"""One Order's lifecycle (ADR-0045): the State of the Packing Sequence (ADR-0008).

Frozen: every transition returns a new Order, so the status thread always reads a whole one.
"""

from dataclasses import dataclass, replace
from enum import StrEnum
from typing import TYPE_CHECKING

if TYPE_CHECKING:
    from hub.teleop.core import _Running


class OrderState(StrEnum):
    """Robot Status `order.state`."""

    PACKING = "packing"
    CLOSING = "closing"
    DONE = "done"
    FAILED = "failed"
    DECLINED = "declined"


@dataclass(frozen=True)
class Order:
    """The latest Order; `run` is its pack while packing."""

    id: str
    state: OrderState
    reason: str = ""
    run: "_Running | None" = None
    # Clock time: when packing times out, then when closing's Exit Time ends.
    deadline_s: float = 0.0

    @classmethod
    def packing(cls, order_id: str, run: "_Running | None", timeout_at_s: float) -> "Order":
        """Accept an Order whose pack `run` has started."""
        return cls(order_id, OrderState.PACKING, run=run, deadline_s=timeout_at_s)

    @classmethod
    def declined(cls, order_id: str, reason: str) -> "Order":
        """Decline an Order; nothing moved."""
        return cls(order_id, OrderState.DECLINED, reason)

    @property
    def is_active(self) -> bool:
        """True while packing or closing: the Bridge belongs to this Order."""
        return self.state in (OrderState.PACKING, OrderState.CLOSING)

    def closing(self, done_at_s: float) -> "Order":
        """The pack finished; the conveyor runs until `done_at_s`."""
        self._require(OrderState.PACKING)
        return replace(self, state=OrderState.CLOSING, run=None, deadline_s=done_at_s)

    def done(self) -> "Order":
        """The Exit Time has passed and the conveyor is off."""
        self._require(OrderState.CLOSING)
        return replace(self, state=OrderState.DONE)

    def failed(self, reason: str) -> "Order":
        """End an active Order; nothing resumes."""
        self._require(OrderState.PACKING, OrderState.CLOSING)
        return replace(self, state=OrderState.FAILED, reason=reason, run=None)

    def _require(self, *states: OrderState) -> None:
        if self.state not in states:
            raise ValueError(f"order {self.id!r} cannot leave {self.state} that way")

    def status(self) -> dict[str, str]:
        """Return Robot Status `order`."""
        return {"id": self.id, "state": str(self.state), "reason": self.reason}
