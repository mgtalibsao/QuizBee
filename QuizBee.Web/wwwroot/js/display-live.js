(() => {
  const root = document.getElementById("display-app");
  if (!root) return;
  const pin = root.dataset.pin;
  const byId = id => document.getElementById(id);
  const connection = new signalR.HubConnectionBuilder().withUrl("/hubs/game").withAutomaticReconnect().build();
  let timerHandle;
  let autoAdvanceHandle;
  const optionLabels = ["A", "B", "C", "D"];

  function renderOptionContent(target, option, index) {
    const marker = document.createElement("span");
    marker.className = "answer-marker";
    marker.textContent = optionLabels[index];
    const copy = document.createElement("span");
    copy.className = "answer-copy";
    copy.textContent = option.isCorrect === null ? option.text : `${option.text} - ${option.answerCount} answer(s)`;
    target.append(marker, copy);
    if (option.isCorrect !== null) {
      const result = document.createElement("span");
      result.className = "answer-result";
      result.textContent = option.isCorrect ? "Correct" : "Incorrect";
      target.append(result);
    }
  }

  const showError = error => {
    const node = byId("display-error");
    node.textContent = error?.message || String(error);
    node.classList.remove("d-none");
  };

  function renderQuestionWinner(result, animation = "None") {
    const target = byId("display-question-winner");
    target.replaceChildren();
    if (!result) return;
    const heading = document.createElement("h3");
    heading.textContent = "Fastest correct";
    target.append(heading);
    if (!result.placements.length) {
      const empty = document.createElement("p");
      empty.textContent = "No correct answer for this question.";
      target.append(empty);
      return;
    }
    result.placements.forEach(entry => {
      const row = document.createElement("div");
      row.className = `winner-row winner-place-${entry.placement} winner-animation-${animation.toLowerCase()}`;
      row.innerHTML = `<strong>${entry.placement}${ordinal(entry.placement)}</strong><span></span><small></small>`;
      row.children[1].textContent = entry.nickname;
      row.children[2].textContent = formatTime(entry.responseMilliseconds);
      target.append(row);
    });
  }

  function renderAnswerChart(entries) {
    const target = byId("display-answer-chart");
    target.replaceChildren();
    target.classList.remove("chart-pop");
    if (!entries?.length) return;
    const heading = document.createElement("h3");
    heading.textContent = "Answer distribution";
    target.append(heading);
    entries.forEach(entry => {
      const row = document.createElement("div");
      row.className = `chart-row option-${entry.label.toLowerCase()} ${entry.isCorrect ? "correct" : ""}`;
      row.innerHTML = `<div class="chart-label"></div><div class="chart-track"><div class="chart-fill"></div></div><strong></strong>`;
      row.children[0].textContent = `${entry.label}. ${entry.text}${entry.isCorrect ? " - Correct" : ""}`;
      row.children[1].firstElementChild.style.width = `${entry.percentage}%`;
      row.children[2].textContent = `${entry.answerCount} (${entry.percentage}%)`;
      target.append(row);
    });
    requestAnimationFrame(() => target.classList.add("chart-pop"));
  }

  function renderLeaderboard(entries, title) {
    const target = byId("display-leaderboard");
    target.replaceChildren();
    if (!entries?.length) return;
    const heading = document.createElement("h3");
    heading.textContent = title;
    target.append(heading);
    entries.forEach(entry => {
      const row = document.createElement("div");
      row.className = "leaderboard-row";
      [entry.rank, entry.nickname, entry.displayMetric].forEach(value => {
        const span = document.createElement("span");
        span.textContent = value;
        row.append(span);
      });
      target.append(row);
    });
  }

  function startTimer(snapshot) {
    clearInterval(timerHandle);
    const target = byId("display-timer");
    target.classList.remove("is-expired");
    if (snapshot.state !== "QuestionOpen" || !snapshot.questionStartedAtUtc || !snapshot.question) {
      target.textContent = snapshot.questionStartedAtUtc &&
        (snapshot.state === "QuestionClosed" || snapshot.state === "Leaderboard")
        ? "Time's up!"
        : "";
      target.classList.toggle("is-expired", target.textContent !== "");
      return;
    }
    const update = () => {
      const elapsed = (Date.now() - new Date(snapshot.questionStartedAtUtc).getTime()) / 1000;
      const seconds = Math.max(0, Math.ceil(snapshot.question.timerSeconds - elapsed));
      target.textContent = seconds > 0 ? `${seconds} sec` : "Time's up!";
      target.classList.toggle("is-expired", seconds === 0);
      if (seconds === 0) {
        clearInterval(timerHandle);
      }
    };
    update();
    if (target.classList.contains("is-expired")) {
      return;
    }
    timerHandle = setInterval(update, 250);
  }

  function startAutoAdvanceTimer(snapshot) {
    clearInterval(autoAdvanceHandle);
    const target = byId("display-auto-advance");
    target.textContent = "";
    if (!snapshot.autoAdvanceAtUtc || snapshot.isAutoAdvancePaused) return;
    const update = () => {
      const seconds = Math.max(0, Math.ceil((new Date(snapshot.autoAdvanceAtUtc).getTime() - Date.now()) / 1000));
      target.textContent = `Next question in ${seconds} sec`;
    };
    update();
    autoAdvanceHandle = setInterval(update, 250);
  }

  function render(snapshot) {
    byId("display-error").classList.add("d-none");
    byId("display-connected-count").textContent = snapshot.connectedPlayerCount;
    byId("display-state").textContent = snapshot.projectorPhase;
    byId("display-progress").textContent = snapshot.currentQuestionNumber > 0
      ? `Question ${snapshot.currentQuestionNumber} of ${snapshot.totalQuestions}` : "";
    byId("display-lobby").classList.toggle("d-none", snapshot.state !== "Lobby");
    const participants = byId("display-participants");
    participants.replaceChildren();
    if (snapshot.state === "Lobby" && snapshot.participantNicknames?.length) {
      const heading = document.createElement("strong");
      heading.textContent = "Ready to play";
      participants.append(heading);
      snapshot.participantNicknames.forEach(nickname => {
        const tag = document.createElement("span");
        tag.textContent = nickname;
        participants.append(tag);
      });
    }
    byId("display-stage").classList.toggle("d-none", snapshot.state === "Lobby");
    byId("display-options").replaceChildren();
    byId("display-question-winner").replaceChildren();
    byId("display-leaderboard").replaceChildren();
    byId("display-answer-chart").replaceChildren();
    const image = byId("display-question-image");
    image.classList.add("d-none");
    const showQuestion = snapshot.projectorPhase === "Question";
    byId("display-options").classList.toggle("d-none", !showQuestion);

    if (snapshot.question && showQuestion) {
      byId("display-question-text").textContent = snapshot.question.text;
      if (snapshot.question.imagePath) {
        image.src = snapshot.question.imagePath;
        image.classList.remove("d-none");
      }
      byId("display-options").dataset.optionCount = snapshot.question.options.length;
      snapshot.question.options.forEach((option, index) => {
        const item = document.createElement("div");
        item.className = `answer-option option-${index + 1} ${option.isCorrect === true ? "correct" : option.isCorrect === false ? "wrong" : ""}`;
        renderOptionContent(item, option, index);
        byId("display-options").append(item);
      });
    } else {
      byId("display-question-text").textContent = snapshot.projectorPhase === "AnswerDistribution"
        ? "How everyone answered"
        : snapshot.projectorPhase === "Winner"
          ? "Fastest correct answer"
          : snapshot.projectorPhase === "Leaderboard"
            ? "Current ranking"
            : snapshot.state === "Completed" ? "Quiz complete" : "Waiting for the host...";
    }

    renderQuestionWinner(snapshot.questionWinner, snapshot.winnerRevealAnimation);
    renderAnswerChart(snapshot.answerDistribution);
    if (snapshot.leaderboard.length) renderLeaderboard(snapshot.leaderboard, snapshot.state === "Completed" ? "Final podium" : "Scoreboard");
    startTimer(snapshot);
    startAutoAdvanceTimer(snapshot);
  }

  const ordinal = rank => rank === 1 ? "st" : rank === 2 ? "nd" : rank === 3 ? "rd" : "th";
  const formatTime = milliseconds => `${(milliseconds / 1000).toFixed(2)} sec`;

  connection.on("StateChanged", render);
  connection.on("PlayerCountChanged", (_total, connected) => byId("display-connected-count").textContent = connected);
  connection.onreconnected(() => connection.invoke("WatchDisplay", pin).catch(showError));
  connection.onclose(showError);
  connection.start().then(() => connection.invoke("WatchDisplay", pin)).catch(showError);
})();
