from collections.abc import Callable, Iterator, Sequence
from pathlib import Path

import torch
from torch import nn
from transformers import AutoModelForObjectDetection

from training.domain.pictures import Box, Find
from training.infrastructure.settings import ModelSettings
from training.infrastructure.views import View

type Labels = list[dict[str, torch.Tensor]]


class Detector(nn.Module):
    def __init__(self, settings: ModelSettings, types: Sequence[str]) -> None:
        super().__init__()
        names = dict(enumerate(types))
        self.types = tuple(types)
        self.inner = AutoModelForObjectDetection.from_pretrained(
            settings.weights,
            revision=settings.revision,
            id2label=names,
            label2id={name: number for number, name in names.items()},
            ignore_mismatched_sizes=True,
        )

    def forward(self, pictures: torch.Tensor) -> tuple[torch.Tensor, torch.Tensor]:
        seen = self.inner(pixel_values=pictures)
        return seen.logits.sigmoid(), seen.pred_boxes

    def loss(self, pictures: torch.Tensor, labels: Labels) -> torch.Tensor:
        loss: torch.Tensor = self.inner(pixel_values=pictures, labels=labels).loss
        return loss

    def groups(self, rate: float, backbone_share: float) -> list[dict[str, object]]:
        def named(wanted: Callable[[str], bool]) -> Iterator[nn.Parameter]:
            return (part for name, part in self.named_parameters() if part.requires_grad and wanted(name))

        return [
            {"params": list(named(lambda name: "backbone" not in name)), "lr": rate},
            {"params": list(named(lambda name: "backbone" in name)), "lr": rate * backbone_share},
        ]


def collate(views: Sequence[View]) -> tuple[torch.Tensor, Labels]:
    return (
        torch.stack([view.points for view in views]),
        [{"class_labels": view.types, "boxes": view.boxes} for view in views],
    )


def to_finds(certainties: torch.Tensor, boxes: torch.Tensor, types: Sequence[str], most: int) -> list[tuple[Find, ...]]:
    count = certainties.shape[-1]
    flat = certainties.flatten(1)
    best, where = flat.topk(min(most, flat.shape[1]))
    return [
        tuple(
            Find(_to_box(types[place % count], boxes[number][place // count].tolist()), certainty)
            for certainty, place in zip(best[number].tolist(), where[number].tolist(), strict=True)
        )
        for number in range(len(flat))
    ]


def find_device() -> torch.device:
    return torch.device("cuda" if torch.cuda.is_available() else "cpu")


def load_weights(file: Path, device: torch.device) -> dict[str, torch.Tensor]:
    weights: dict[str, torch.Tensor] = torch.load(file, map_location=device, weights_only=True)
    return weights


def _to_box(name: str, middle: Sequence[float]) -> Box:
    x, y, width, height = middle
    left, top = max(x - width / 2, 0), max(y - height / 2, 0)
    right, bottom = min(x + width / 2, 1), min(y + height / 2, 1)
    return Box(name, left, top, max(right - left, 0), max(bottom - top, 0))
